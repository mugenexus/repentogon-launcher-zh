using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class LauncherZH {
    delegate bool Visit(IntPtr h, IntPtr arg);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern bool EnumWindows(Visit f, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Visit f, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder text, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr Message(IntPtr h, int msg, int count, StringBuilder text, uint flags, uint ms, out IntPtr result);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    const uint SWP_NOACTIVATE = 0x0010;
    const uint SWP_SHOWWINDOW = 0x0040;

    static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    static string LauncherPath;
    static Dictionary<string, string> labels;
    static int pid;
    static bool audit;
    static HashSet<string> observed = new HashSet<string>();
    static IntPtr dockTarget = IntPtr.Zero;
    static int dockTargetArea = 0;

    static string ResolveLauncherPath() {
        string envPath = Environment.GetEnvironmentVariable("REPENTOGON_LAUNCHER");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath.Trim()))
            return Path.GetFullPath(envPath.Trim());
        string cfg = Path.Combine(Home, "launcher.txt");
        if (File.Exists(cfg)) {
            string line = File.ReadAllText(cfg, Encoding.UTF8).Trim().Trim('"');
            if (!string.IsNullOrWhiteSpace(line) && File.Exists(line))
                return Path.GetFullPath(line);
        }
        string sibling = Path.Combine(Home, "REPENTOGONLauncher.exe");
        if (File.Exists(sibling))
            return Path.GetFullPath(sibling);
        return null;
    }

    static void Trace(string s) {
        if (audit && observed.Add(s)) File.AppendAllText(Path.Combine(Home, "audit.txt"), s + "\r\n");
    }

    static string Read(IntPtr h) {
        var buf = new StringBuilder(1024);
        IntPtr result;
        return Message(h, 13, buf.Capacity, buf, 2, 100, out result) == IntPtr.Zero ? "" : buf.ToString();
    }

    static bool Translate(IntPtr h, IntPtr parent) {
        int id;
        GetWindowThreadProcessId(h, out id);
        if (id != pid) return true;
        var cls = new StringBuilder(128);
        GetClassName(h, cls, 128);
        string type = cls.ToString();
        if (parent != IntPtr.Zero && type != "Button" && type != "Static") return true;
        string text = Read(h), zh;
        if (text.Length == 0) return true;
        string key = text.Replace("&", "").Trim();
        if (!labels.TryGetValue(key, out zh)) {
            if (parent == IntPtr.Zero && key.StartsWith("REPENTOGON Launcher v"))
                zh = key.Replace("REPENTOGON Launcher", "忏悔龙启动器");
            else if (key.StartsWith("An update is available for the launcher.")) {
                var versions = Regex.Matches(key, @"v[0-9.]+[-a-z0-9]*");
                if (versions.Count != 2) return true;
                zh = "启动器有新版本。\r\n将从 " + versions[0] + " 更新至 " + versions[1] + "。\r\n\r\n现在更新吗？";
            } else return true;
        }
        if (text == zh) return true;
        IntPtr result;
        Message(h, 12, 0, new StringBuilder(zh), 2, 150, out result);
        if (audit) Trace(type + " " + key + " => " + Read(h));
        return true;
    }

    static bool Window(IntPtr h, IntPtr unused) {
        int id;
        GetWindowThreadProcessId(h, out id);
        if (id == pid) {
            Translate(h, IntPtr.Zero);
            EnumChildWindows(h, Translate, h);

            if (IsWindowVisible(h) && !IsIconic(h)) {
                string title = Read(h);
                if (title.Contains("忏悔龙启动器") || title.Contains("REPENTOGON Launcher")
                    || title.Contains("忏悔龙模组管理器") || title.Contains("REPENTOGON Mod Manager")) {
                    if (!title.Contains("更新") && !title.Contains("Updater")) {
                        RECT r;
                        if (GetWindowRect(h, out r)) {
                            int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                            int area = w * ht;
                            if (w >= 280 && ht >= 200 && area > dockTargetArea) {
                                dockTargetArea = area;
                                dockTarget = h;
                            }
                        }
                    }
                }
            }
        }
        return true;
    }

    class DockBar : Form {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public DockBar(Action onOpenManager, Action onConflictCheck, Action onHide) {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Height = 36;
            Width = 420;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Microsoft YaHei UI", 9f);

            var border = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 6, 4), BorderStyle = BorderStyle.FixedSingle };
            var lbl = new Label {
                Text = "中文增强",
                AutoSize = true,
                ForeColor = Color.FromArgb(70, 70, 80),
                Location = new Point(10, 9)
            };
            var btnMgr = new Button {
                Text = "分组模组管理器",
                Width = 118,
                Height = 26,
                Location = new Point(74, 4),
                FlatStyle = FlatStyle.System
            };
            btnMgr.Click += (s, e) => onOpenManager();

            var btnConflict = new Button {
                Text = "冲突检查",
                Width = 76,
                Height = 26,
                Location = new Point(198, 4),
                FlatStyle = FlatStyle.System
            };
            btnConflict.Click += (s, e) => onConflictCheck();

            var btnHide = new Button {
                Text = "×",
                Width = 26,
                Height = 26,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                ForeColor = Color.FromArgb(110, 110, 110)
            };
            btnHide.FlatAppearance.BorderSize = 0;
            btnHide.Click += (s, e) => onHide();

            border.Controls.Add(btnHide);
            border.Controls.Add(btnConflict);
            border.Controls.Add(btnMgr);
            border.Controls.Add(lbl);
            Controls.Add(border);
        }
    }

    class AppContext : ApplicationContext {
        readonly System.Windows.Forms.Timer timer;
        readonly DockBar bar;
        IsaacModManager.MainForm managerForm;
        bool barHidden = false;
        int absent = 0;

        public AppContext() {
            bar = new DockBar(OpenManager, OpenConflictCheck, () => {
                barHidden = true;
                bar.Hide();
            });
            timer = new System.Windows.Forms.Timer { Interval = 250 };
            timer.Tick += OnTick;
            timer.Start();
            OnTick(null, EventArgs.Empty);
        }

        void OpenManager() {
            if (managerForm == null || managerForm.IsDisposed) {
                managerForm = new IsaacModManager.MainForm();
                managerForm.FormClosed += (s, e) => { managerForm = null; };
                managerForm.Show();
            } else {
                if (managerForm.WindowState == FormWindowState.Minimized)
                    managerForm.WindowState = FormWindowState.Normal;
                managerForm.BringToFront();
                SetForegroundWindow(managerForm.Handle);
            }
        }

        void OpenConflictCheck() {
            OpenManager();
            if (managerForm != null && !managerForm.IsDisposed)
                managerForm.TriggerConflictCheck();
        }

        void OnTick(object sender, EventArgs e) {
            bool found = false;
            dockTarget = IntPtr.Zero;
            dockTargetArea = 0;

            foreach (var p in Process.GetProcessesByName("REPENTOGONLauncher")) using (p) {
                try {
                    if (!String.Equals(p.MainModule.FileName, LauncherPath, StringComparison.OrdinalIgnoreCase)) continue;
                    found = true;
                    pid = p.Id;
                    EnumWindows(Window, IntPtr.Zero);
                } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
            }

            if (!barHidden && dockTarget != IntPtr.Zero && IsWindow(dockTarget) && IsWindowVisible(dockTarget) && !IsIconic(dockTarget)) {
                IntPtr fg = GetForegroundWindow();
                int fgPid = 0;
                if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid);
                bool active = (fg == dockTarget) || (bar.Visible && fg == bar.Handle) || (fgPid == pid);

                RECT r;
                if (active && GetWindowRect(dockTarget, out r)) {
                    int x = r.Left + 8;
                    int y = r.Bottom + 2;
                    int w = Math.Max(316, r.Right - r.Left - 16);
                    SetWindowPos(bar.Handle, HWND_TOPMOST, x, y, w, bar.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                    if (!bar.Visible) bar.Show();
                } else if (bar.Visible) {
                    bar.Hide();
                }
            } else if (bar.Visible) {
                bar.Hide();
            }

            bool mgrOpen = managerForm != null && !managerForm.IsDisposed && managerForm.Visible;
            absent = (found || mgrOpen) ? 0 : absent + 1;
            if (absent >= 36) {
                timer.Stop();
                bar.Dispose();
                ExitThread();
            }
        }
    }

    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        bool onlyManager = false;
        bool attachOnly = false;
        foreach (var a in args) {
            if (string.Equals(a, "--mod-manager", StringComparison.OrdinalIgnoreCase)) onlyManager = true;
            if (string.Equals(a, "--attach", StringComparison.OrdinalIgnoreCase)) attachOnly = true;
        }
        if (onlyManager) {
            Application.Run(new IsaacModManager.MainForm());
            return;
        }

        audit = File.Exists(Path.Combine(Home, "audit.on"));
        LauncherPath = ResolveLauncherPath();
        if (string.IsNullOrEmpty(LauncherPath)) {
            MessageBox.Show(
                "未找到官方 REPENTOGONLauncher.exe。\r\n请在同目录创建 launcher.txt 写入官方启动器完整路径，或将本程序与官方启动器放在同一目录。",
                "无法启动忏悔龙"
            );
            return;
        }

        if (!attachOnly) {
            string tail = Regex.Replace(Environment.CommandLine, @"^\s*(?:""[^""]*""|\S+)\s*", "");
            try {
                using (var child = Process.Start(new ProcessStartInfo(LauncherPath, tail) {
                    WorkingDirectory = Path.GetDirectoryName(LauncherPath),
                    UseShellExecute = false
                })) {
                    pid = child.Id;
                }
            } catch (Exception e) {
                MessageBox.Show(e.Message, "无法启动忏悔龙");
                return;
            }
        }

        try {
            labels = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(
                File.ReadAllText(Path.Combine(Home, "labels.json"), Encoding.UTF8));
        } catch (Exception e) {
            Debug.WriteLine(e.Message);
            labels = new Dictionary<string, string>();
        }

        Application.Run(new AppContext());
    }
}
