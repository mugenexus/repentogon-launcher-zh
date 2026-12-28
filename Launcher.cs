using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class LauncherZH {
    delegate bool Visit(IntPtr h, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit f, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Visit f, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder text, int n);
    [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr Message(IntPtr h, int msg, int count, StringBuilder text, uint flags, uint ms, out IntPtr result);

    static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    static string LauncherPath;
    static Dictionary<string, string> labels;
    static int pid;
    static bool audit;
    static HashSet<string> observed = new HashSet<string>();

    static string ResolveLauncherPath() {
        string envPath = Environment.GetEnvironmentVariable("REPENTOGON_LAUNCHER");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath.Trim())) {
            return Path.GetFullPath(envPath.Trim());
        }
        string cfg = Path.Combine(Home, "launcher.txt");
        if (File.Exists(cfg)) {
            string line = File.ReadAllText(cfg, Encoding.UTF8).Trim().Trim('"');
            if (!string.IsNullOrWhiteSpace(line) && File.Exists(line)) {
                return Path.GetFullPath(line);
            }
        }
        string sibling = Path.Combine(Home, "REPENTOGONLauncher.exe");
        if (File.Exists(sibling)) {
            return Path.GetFullPath(sibling);
        }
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
        }
        return true;
    }

    static void Main(string[] args) {
        audit = File.Exists(Path.Combine(Home, "audit.on"));
        LauncherPath = ResolveLauncherPath();
        if (string.IsNullOrEmpty(LauncherPath)) {
            MessageBox.Show(
                "未找到官方 REPENTOGONLauncher.exe。\r\n请在同目录创建 launcher.txt 写入官方启动器完整路径，或将本程序与官方启动器放在同一目录。",
                "无法启动忏悔龙"
            );
            return;
        }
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
        try {
            labels = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(
                File.ReadAllText(Path.Combine(Home, "labels.json"), Encoding.UTF8));
            // The updater may relaunch the official program under a different PID.
            int absent = 0;
            while (absent < 30) {
                bool found = false;
                foreach (var p in Process.GetProcessesByName("REPENTOGONLauncher")) using (p) {
                    try {
                        if (!String.Equals(p.MainModule.FileName, LauncherPath, StringComparison.OrdinalIgnoreCase)) continue;
                        found = true;
                        pid = p.Id;
                        EnumWindows(Window, IntPtr.Zero);
                    } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
                }
                absent = found ? 0 : absent + 1;
                Thread.Sleep(300);
            }
        } catch (Exception e) {
            Debug.WriteLine(e.Message);
        }
    }
}
