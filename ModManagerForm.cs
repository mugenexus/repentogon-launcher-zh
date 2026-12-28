using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Xml;

namespace IsaacModManager
{
    public class AppConfig
    {
        public string ModsPath { get; set; }
        public string LauncherPath { get; set; }
        public Dictionary<string, List<string>> Groups { get; set; }
        public Dictionary<string, List<string>> Presets { get; set; }
        public Dictionary<string, string> Notes { get; set; }

        public AppConfig()
        {
            ModsPath = "";
            LauncherPath = "";
            Groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Presets = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public class ModInfo
    {
        public string FolderName { get; set; }
        public string FullPath { get; set; }
        public string DisplayName { get; set; }
        public string Version { get; set; }
        public string WorkshopId { get; set; }
        public string Description { get; set; }
        public bool Enabled { get; set; }
        public List<string> Tags { get; set; }

        public ModInfo()
        {
            Tags = new List<string>();
        }
    }

    public class MainForm : Form
    {
        const string GroupAll = "::ALL::";
        const string GroupEnabled = "::ENABLED::";
        const string GroupDisabled = "::DISABLED::";
        const string GroupUngrouped = "::UNGROUPED::";

        readonly string appDir = AppDomain.CurrentDomain.BaseDirectory;
        readonly string configFile;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        AppConfig config = new AppConfig();
        List<ModInfo> allMods = new List<ModInfo>();
        string activeGroupKey = GroupAll;
        bool suppressItemCheck = false;
        bool suppressGroupCheck = false;
        bool suppressNoteChange = false;
        bool noteDirty = false;
        ModInfo currentDetailMod = null;

        TextBox txtModsPath;
        Label lblStatus;
        TabControl leftTabs;
        ListBox lstGroups;
        ListBox lstPresets;
        TextBox txtSearch;
        ListView lvMods;
        Label lblDetailTitle;
        Label lblDetailMeta;
        CheckedListBox clbModGroups;
        TextBox txtNote;
        TextBox txtDescription;
        Button btnOpenFolder;
        Button btnOpenWorkshop;
        ContextMenuStrip ctxMod;

        public MainForm()
        {
            configFile = Path.Combine(appDir, "config.json");
            Text = "以撒模组管理器 (REPENTOGON 兼容)";
            Size = new Size(1180, 720);
            MinimumSize = new Size(920, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9f);

            LoadConfig();
            BuildUi();
            ReloadMods();
        }

        void BuildUi()
        {
            // Top bar
            var topPanel = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(10, 8, 10, 6) };
            var lblPath = new Label { Text = "mods 目录:", AutoSize = true, Location = new Point(10, 12) };
            txtModsPath = new TextBox { Location = new Point(82, 9), Width = 470, ReadOnly = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            txtModsPath.Text = config.ModsPath;

            var btnBrowse = new Button { Text = "选择目录", Width = 78, Height = 26, Location = new Point(560, 7), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnBrowse.Click += (s, e) => BrowseModsPath();

            var btnRefresh = new Button { Text = "刷新", Width = 62, Height = 26, Location = new Point(644, 7), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnRefresh.Click += (s, e) => ReloadMods();

            var btnConflict = new Button { Text = "冲突检查", Width = 78, Height = 26, Location = new Point(712, 7), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnConflict.Click += (s, e) => ShowConflictCheck();

            var btnLaunch = new Button { Text = "启动游戏", Width = 84, Height = 26, Location = new Point(796, 7), Anchor = AnchorStyles.Top | AnchorStyles.Right, Font = new Font(Font, FontStyle.Bold) };
            btnLaunch.Click += (s, e) => LaunchGame();

            topPanel.Resize += (s, e) =>
            {
                int right = topPanel.ClientSize.Width - 10;
                btnLaunch.Left = right - btnLaunch.Width; right = btnLaunch.Left - 6;
                btnConflict.Left = right - btnConflict.Width; right = btnConflict.Left - 6;
                btnRefresh.Left = right - btnRefresh.Width; right = btnRefresh.Left - 6;
                btnBrowse.Left = right - btnBrowse.Width; right = btnBrowse.Left - 8;
                txtModsPath.Width = Math.Max(120, right - txtModsPath.Left);
            };

            lblStatus = new Label { Location = new Point(10, 40), AutoSize = true, ForeColor = Color.FromArgb(60, 60, 60) };
            topPanel.Controls.AddRange(new Control[] { lblPath, txtModsPath, btnBrowse, btnRefresh, btnConflict, btnLaunch, lblStatus });

            // Main layout
            var splitLeft = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, Padding = new Padding(8, 0, 8, 8) };
            var splitRight = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
            splitLeft.Panel2.Controls.Add(splitRight);

            // Left tabs: 分组 / 预设
            leftTabs = new TabControl { Dock = DockStyle.Fill };
            var tabGroups = new TabPage("分组");
            var tabPresets = new TabPage("预设方案");

            lstGroups = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            lstGroups.SelectedIndexChanged += (s, e) => OnGroupSelected();

            var grpBtnPanel = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 108, ColumnCount = 3, RowCount = 3, Padding = new Padding(1) };
            for (int i = 0; i < 3; i++) grpBtnPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int i = 0; i < 3; i++) grpBtnPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));

            var btnNewGrp = MakeBtn("新建", (s, e) => CreateGroup());
            var btnRenGrp = MakeBtn("重命名", (s, e) => RenameGroup());
            var btnDelGrp = MakeBtn("删除", (s, e) => DeleteGroup());
            var btnGrpOn = MakeBtn("启用此组", (s, e) => ApplyGroupAction(true, false));
            var btnGrpOff = MakeBtn("禁用此组", (s, e) => ApplyGroupAction(false, false));
            var btnGrpOnly = MakeBtn("仅启此组", (s, e) => ApplyGroupAction(true, true));
            var btnAllOn = MakeBtn("全部启用", (s, e) => SetAllMods(true));
            var btnAllOff = MakeBtn("全部禁用", (s, e) => SetAllMods(false));
            var allRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            allRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            allRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            allRow.Controls.Add(btnAllOn, 0, 0);
            allRow.Controls.Add(btnAllOff, 1, 0);

            grpBtnPanel.Controls.Add(btnNewGrp, 0, 0);
            grpBtnPanel.Controls.Add(btnRenGrp, 1, 0);
            grpBtnPanel.Controls.Add(btnDelGrp, 2, 0);
            grpBtnPanel.Controls.Add(btnGrpOn, 0, 1);
            grpBtnPanel.Controls.Add(btnGrpOff, 1, 1);
            grpBtnPanel.Controls.Add(btnGrpOnly, 2, 1);
            grpBtnPanel.Controls.Add(allRow, 0, 2);
            grpBtnPanel.SetColumnSpan(allRow, 3);

            tabGroups.Controls.Add(lstGroups);
            tabGroups.Controls.Add(grpBtnPanel);

            lstPresets = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            var presetBtnPanel = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 104, ColumnCount = 2, RowCount = 3, Padding = new Padding(2) };
            for (int i = 0; i < 2; i++) presetBtnPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int i = 0; i < 3; i++) presetBtnPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));

            var btnSavePreset = MakeBtn("保存当前为预设", (s, e) => SavePreset());
            var btnApplyPreset = MakeBtn("应用所选预设", (s, e) => ApplyPreset());
            var btnDelPreset = MakeBtn("删除预设", (s, e) => DeletePreset());
            var btnExportPreset = MakeBtn("导出 JSON", (s, e) => ExportPresets());
            var btnImportPreset = MakeBtn("导入 JSON", (s, e) => ImportPresets());

            presetBtnPanel.Controls.Add(btnSavePreset, 0, 0);
            presetBtnPanel.SetColumnSpan(btnSavePreset, 2);
            presetBtnPanel.Controls.Add(btnApplyPreset, 0, 1);
            presetBtnPanel.Controls.Add(btnDelPreset, 1, 1);
            presetBtnPanel.Controls.Add(btnExportPreset, 0, 2);
            presetBtnPanel.Controls.Add(btnImportPreset, 1, 2);

            tabPresets.Controls.Add(lstPresets);
            tabPresets.Controls.Add(presetBtnPanel);

            leftTabs.TabPages.Add(tabGroups);
            leftTabs.TabPages.Add(tabPresets);
            splitLeft.Panel1.Controls.Add(leftTabs);

            // Center: Search + ListView
            var searchPanel = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(0, 4, 0, 4) };
            var lblSearch = new Label { Text = "搜索:", AutoSize = true, Location = new Point(2, 9) };
            txtSearch = new TextBox { Location = new Point(44, 6), Width = 300, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            txtSearch.TextChanged += (s, e) => PopulateModList();
            searchPanel.Resize += (s, e) => { txtSearch.Width = Math.Max(100, searchPanel.ClientSize.Width - 48); };
            searchPanel.Controls.Add(lblSearch);
            searchPanel.Controls.Add(txtSearch);

            lvMods = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                MultiSelect = true
            };
            lvMods.Columns.Add("模组名称", 210);
            lvMods.Columns.Add("备注", 165);
            lvMods.Columns.Add("分组", 115);
            lvMods.Columns.Add("版本", 60);
            lvMods.Columns.Add("文件夹", 160);
            lvMods.ItemCheck += LvMods_ItemCheck;
            lvMods.SelectedIndexChanged += (s, e) => UpdateDetailsPanel();

            ctxMod = new ContextMenuStrip();
            ctxMod.Opening += BuildContextMenu;
            lvMods.ContextMenuStrip = ctxMod;

            splitRight.Panel1.Controls.Add(lvMods);
            splitRight.Panel1.Controls.Add(searchPanel);

            // Right: Details
            var detailPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, Padding = new Padding(8, 4, 4, 4) };
            detailPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            detailPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            lblDetailTitle = new Label { Text = "未选中模组", AutoSize = true, MaximumSize = new Size(260, 0), Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 2, 0, 4) };
            lblDetailMeta = new Label { Text = "", AutoSize = true, MaximumSize = new Size(260, 0), ForeColor = Color.FromArgb(90, 90, 90), Margin = new Padding(0, 0, 0, 8) };
            var lblGrpTitle = new Label { Text = "所属分组（勾选即可加入/移出）:", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };

            clbModGroups = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            clbModGroups.ItemCheck += ClbModGroups_ItemCheck;

            var lblNoteTitle = new Label { Text = "自定义备注（自动保存，支持中文搜索）:", AutoSize = true, Margin = new Padding(0, 6, 0, 2) };
            txtNote = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, Enabled = false };
            txtNote.TextChanged += TxtNote_TextChanged;
            txtNote.Leave += (s, e) => FlushNoteSave();

            var lblDescTitle = new Label { Text = "模组原说明:", AutoSize = true, Margin = new Padding(0, 6, 0, 2) };
            txtDescription = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window };

            var detailBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 0) };
            btnOpenFolder = new Button { Text = "打开目录", Width = 92, Height = 26, Enabled = false };
            btnOpenFolder.Click += (s, e) => OpenSelectedFolder();
            btnOpenWorkshop = new Button { Text = "创意工坊", Width = 92, Height = 26, Enabled = false };
            btnOpenWorkshop.Click += (s, e) => OpenSelectedWorkshop();
            detailBtns.Controls.Add(btnOpenFolder);
            detailBtns.Controls.Add(btnOpenWorkshop);

            detailPanel.Resize += (s, e) =>
            {
                int w = Math.Max(160, detailPanel.ClientSize.Width - 16);
                lblDetailTitle.MaximumSize = new Size(w, 0);
                lblDetailMeta.MaximumSize = new Size(w, 0);
            };
            detailPanel.Controls.Add(lblDetailTitle, 0, 0);
            detailPanel.Controls.Add(lblDetailMeta, 0, 1);
            detailPanel.Controls.Add(lblGrpTitle, 0, 2);
            detailPanel.Controls.Add(clbModGroups, 0, 3);
            detailPanel.Controls.Add(lblNoteTitle, 0, 4);
            detailPanel.Controls.Add(txtNote, 0, 5);
            detailPanel.Controls.Add(lblDescTitle, 0, 6);
            detailPanel.Controls.Add(txtDescription, 0, 7);
            detailPanel.Controls.Add(detailBtns, 0, 8);
            splitRight.Panel2.Controls.Add(detailPanel);

            Controls.Add(splitLeft);
            Controls.Add(topPanel);

            FormClosing += (s, e) => FlushNoteSave();

            Load += (s, e) =>
            {
                float scale = 1f;
                using (var g = CreateGraphics()) scale = Math.Max(1f, g.DpiX / 96f);
                int leftW = (int)(276 * scale);
                int rightW = (int)(300 * scale);
                if (splitLeft.ClientSize.Width > leftW + 380)
                {
                    splitLeft.Panel1MinSize = Math.Min(leftW, 240);
                    splitLeft.SplitterDistance = leftW;
                }
                if (splitRight.ClientSize.Width > rightW + 340)
                {
                    splitRight.Panel2MinSize = Math.Min(rightW, 260);
                    splitRight.SplitterDistance = splitRight.ClientSize.Width - rightW;
                }
            };
        }

        Button MakeBtn(string text, EventHandler onClick)
        {
            var b = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(2) };
            b.Click += onClick;
            return b;
        }

        void LoadConfig()
        {
            try
            {
                if (File.Exists(configFile))
                {
                    var loaded = json.Deserialize<AppConfig>(File.ReadAllText(configFile, Encoding.UTF8));
                    if (loaded != null) config = loaded;
                }
            }
            catch { }

            config.Groups = config.Groups == null
                ? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, List<string>>(config.Groups, StringComparer.OrdinalIgnoreCase);
            config.Presets = config.Presets == null
                ? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, List<string>>(config.Presets, StringComparer.OrdinalIgnoreCase);
            config.Notes = config.Notes == null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(config.Notes, StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrEmpty(config.ModsPath) || !Directory.Exists(config.ModsPath))
                config.ModsPath = DetectModsPath();

            if (string.IsNullOrEmpty(config.LauncherPath) || !File.Exists(config.LauncherPath))
                config.LauncherPath = DetectLauncherPath();
        }

        void SaveConfig()
        {
            try
            {
                File.WriteAllText(configFile, json.Serialize(config), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存配置失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        string DetectModsPath()
        {
            var candidates = new[]
            {
                @"D:\SteamLibrary\steamapps\common\The Binding of Isaac Rebirth\mods",
                @"C:\Program Files (x86)\Steam\steamapps\common\The Binding of Isaac Rebirth\mods",
                @"E:\SteamLibrary\steamapps\common\The Binding of Isaac Rebirth\mods",
                @"F:\SteamLibrary\steamapps\common\The Binding of Isaac Rebirth\mods"
            };
            foreach (var c in candidates)
                if (Directory.Exists(c)) return c;
            return "";
        }

        string DetectLauncherPath()
        {
            var candidates = new[]
            {
                @"C:\app\chl-zh\REPENTOGONLauncherZH.exe",
                @"C:\app\chl\REPENTOGONLauncher.exe"
            };
            foreach (var c in candidates)
                if (File.Exists(c)) return c;
            return "";
        }

        bool EnsureGameClosed()
        {
            if (Process.GetProcessesByName("isaac-ng").Length > 0)
            {
                MessageBox.Show("检测到 isaac-ng.exe 正在运行，请先退出游戏再修改模组状态。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        void BrowseModsPath()
        {
            using (var dlg = new FolderBrowserDialog { Description = "选择以撒的结合 mods 文件夹", SelectedPath = config.ModsPath })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    config.ModsPath = dlg.SelectedPath;
                    txtModsPath.Text = config.ModsPath;
                    SaveConfig();
                    ReloadMods();
                }
            }
        }

        void ReloadMods()
        {
            allMods.Clear();
            if (!string.IsNullOrEmpty(config.ModsPath) && Directory.Exists(config.ModsPath))
            {
                foreach (var dir in Directory.GetDirectories(config.ModsPath).OrderBy(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
                {
                    allMods.Add(ParseMod(dir));
                }
            }
            PopulateGroupsList();
            PopulatePresetsList();
            PopulateModList();
            UpdateStatus();
            UpdateDetailsPanel();
        }

        ModInfo ParseMod(string dir)
        {
            var info = new ModInfo
            {
                FolderName = Path.GetFileName(dir),
                FullPath = dir,
                DisplayName = Path.GetFileName(dir),
                Version = "",
                WorkshopId = "",
                Description = "",
                Enabled = !File.Exists(Path.Combine(dir, "disable.it"))
            };

            string meta = Path.Combine(dir, "metadata.xml");
            if (File.Exists(meta))
            {
                string raw = "";
                try
                {
                    raw = File.ReadAllText(meta, Encoding.UTF8);
                    var doc = new XmlDocument();
                    doc.LoadXml(raw);
                    var nameNode = doc.SelectSingleNode("/metadata/name");
                    var verNode = doc.SelectSingleNode("/metadata/version");
                    var idNode = doc.SelectSingleNode("/metadata/id");
                    var descNode = doc.SelectSingleNode("/metadata/description");
                    if (nameNode != null && !string.IsNullOrWhiteSpace(nameNode.InnerText)) info.DisplayName = nameNode.InnerText.Trim();
                    if (verNode != null) info.Version = verNode.InnerText.Trim();
                    if (idNode != null) info.WorkshopId = idNode.InnerText.Trim();
                    if (descNode != null) info.Description = descNode.InnerText.Replace("\r\n", "\n").Replace("\n", "\r\n").Trim();
                }
                catch
                {
                    info.DisplayName = RegexTag(raw, "name") ?? info.FolderName;
                    info.Version = RegexTag(raw, "version") ?? "";
                    info.WorkshopId = RegexTag(raw, "id") ?? "";
                    info.Description = (RegexTag(raw, "description") ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n").Trim();
                }
            }

            if (string.IsNullOrEmpty(info.WorkshopId))
            {
                var m = Regex.Match(info.FolderName, @"_(\d{7,12})$");
                if (m.Success) info.WorkshopId = m.Groups[1].Value;
            }
            return info;
        }

        string RegexTag(string xml, string tag)
        {
            var m = Regex.Match(xml, "<" + tag + @">(.*?)</" + tag + ">", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : null;
        }

        string GetModNote(string folder)
        {
            string val;
            return (!string.IsNullOrEmpty(folder) && config.Notes.TryGetValue(folder, out val) && val != null) ? val : "";
        }

        string OneLine(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : Regex.Replace(s.Trim(), @"\s+", " ");
        }

        void FlushNoteSave()
        {
            if (!noteDirty) return;
            noteDirty = false;
            SaveConfig();
        }

        void TxtNote_TextChanged(object sender, EventArgs e)
        {
            if (suppressNoteChange || currentDetailMod == null) return;
            string val = (txtNote.Text ?? "").Trim();
            if (val.Length == 0) config.Notes.Remove(currentDetailMod.FolderName);
            else config.Notes[currentDetailMod.FolderName] = val;
            noteDirty = true;

            string display = OneLine(val);
            foreach (ListViewItem li in lvMods.Items)
            {
                var m = li.Tag as ModInfo;
                if (m != null && m.FolderName.Equals(currentDetailMod.FolderName, StringComparison.OrdinalIgnoreCase))
                {
                    if (li.SubItems.Count > 1) li.SubItems[1].Text = display;
                    break;
                }
            }
        }

        void EditSelectedModNote()
        {
            if (lvMods.SelectedItems.Count == 0) return;
            var m = (ModInfo)lvMods.SelectedItems[0].Tag;
            string cur = GetModNote(m.FolderName);
            string next = PromptText("编辑模组备注", "为「" + m.DisplayName + "」设置中文备注（留空清除）:", cur);
            if (next == null) return;
            if (next.Length == 0) config.Notes.Remove(m.FolderName);
            else config.Notes[m.FolderName] = next;
            noteDirty = false;
            SaveConfig();
            PopulateModList();
            UpdateDetailsPanel();
        }

        List<string> GetGroupsForMod(string folder)
        {
            var res = new List<string>();
            foreach (var kv in config.Groups.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (kv.Value != null && kv.Value.Contains(folder, StringComparer.OrdinalIgnoreCase))
                    res.Add(kv.Key);
            }
            return res;
        }

        class GroupListItem
        {
            public string Key { get; set; }
            public string Label { get; set; }
            public override string ToString() { return Label; }
        }

        void PopulateGroupsList()
        {
            string prev = activeGroupKey;
            lstGroups.Items.Clear();

            int en = allMods.Count(m => m.Enabled);
            int dis = allMods.Count - en;
            int ung = allMods.Count(m => GetGroupsForMod(m.FolderName).Count == 0);

            lstGroups.Items.Add(new GroupListItem { Key = GroupAll, Label = string.Format("全部模组 ({0})", allMods.Count) });
            lstGroups.Items.Add(new GroupListItem { Key = GroupEnabled, Label = string.Format("已启用 ({0})", en) });
            lstGroups.Items.Add(new GroupListItem { Key = GroupDisabled, Label = string.Format("已禁用 ({0})", dis) });
            lstGroups.Items.Add(new GroupListItem { Key = GroupUngrouped, Label = string.Format("未分组 ({0})", ung) });

            foreach (var g in config.Groups.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                int cnt = allMods.Count(m => config.Groups[g].Contains(m.FolderName, StringComparer.OrdinalIgnoreCase));
                lstGroups.Items.Add(new GroupListItem { Key = g, Label = string.Format("[组] {0} ({1})", g, cnt) });
            }

            int idx = 0;
            for (int i = 0; i < lstGroups.Items.Count; i++)
            {
                if (((GroupListItem)lstGroups.Items[i]).Key.Equals(prev, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            lstGroups.SelectedIndex = idx;
        }

        void PopulatePresetsList()
        {
            string prev = lstPresets.SelectedItem as string;
            lstPresets.Items.Clear();
            foreach (var p in config.Presets.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
                lstPresets.Items.Add(p);
            if (prev != null && lstPresets.Items.Contains(prev))
                lstPresets.SelectedItem = prev;
        }

        void OnGroupSelected()
        {
            var item = lstGroups.SelectedItem as GroupListItem;
            if (item == null) return;
            activeGroupKey = item.Key;
            PopulateModList();
        }

        bool IsCustomGroupSelected()
        {
            return !string.IsNullOrEmpty(activeGroupKey)
                && activeGroupKey != GroupAll
                && activeGroupKey != GroupEnabled
                && activeGroupKey != GroupDisabled
                && activeGroupKey != GroupUngrouped
                && config.Groups.ContainsKey(activeGroupKey);
        }

        void PopulateModList()
        {
            string selectedFolder = lvMods.SelectedItems.Count > 0 ? ((ModInfo)lvMods.SelectedItems[0].Tag).FolderName : null;
            string q = (txtSearch.Text ?? "").Trim();

            suppressItemCheck = true;
            lvMods.BeginUpdate();
            lvMods.Items.Clear();

            foreach (var m in allMods)
            {
                var groups = GetGroupsForMod(m.FolderName);
                if (activeGroupKey == GroupEnabled && !m.Enabled) continue;
                if (activeGroupKey == GroupDisabled && m.Enabled) continue;
                if (activeGroupKey == GroupUngrouped && groups.Count > 0) continue;
                if (IsCustomGroupSelected() && !groups.Contains(activeGroupKey, StringComparer.OrdinalIgnoreCase)) continue;

                string note = GetModNote(m.FolderName);
                if (q.Length > 0)
                {
                    bool hit = m.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || note.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || m.FolderName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || m.WorkshopId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }

                var li = new ListViewItem(m.DisplayName) { Checked = m.Enabled, Tag = m };
                li.SubItems.Add(OneLine(note));
                li.SubItems.Add(string.Join(", ", groups));
                li.SubItems.Add(m.Version);
                li.SubItems.Add(m.FolderName);
                li.ForeColor = m.Enabled ? SystemColors.WindowText : Color.Gray;
                if (selectedFolder != null && m.FolderName.Equals(selectedFolder, StringComparison.OrdinalIgnoreCase))
                    li.Selected = true;
                lvMods.Items.Add(li);
            }

            lvMods.EndUpdate();
            suppressItemCheck = false;
        }

        void LvMods_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (suppressItemCheck) return;
            if (!EnsureGameClosed())
            {
                e.NewValue = e.CurrentValue;
                return;
            }
            var m = (ModInfo)lvMods.Items[e.Index].Tag;
            bool enable = e.NewValue == CheckState.Checked;
            if (!WriteModState(m, enable))
            {
                e.NewValue = e.CurrentValue;
                return;
            }
            lvMods.Items[e.Index].ForeColor = enable ? SystemColors.WindowText : Color.Gray;
            BeginInvoke((Action)(() =>
            {
                UpdateStatus();
                PopulateGroupsList();
            }));
        }

        bool WriteModState(ModInfo m, bool enable)
        {
            try
            {
                string flag = Path.Combine(m.FullPath, "disable.it");
                if (enable)
                {
                    if (File.Exists(flag)) File.Delete(flag);
                }
                else
                {
                    if (!File.Exists(flag)) File.WriteAllBytes(flag, new byte[0]);
                }
                m.Enabled = enable;
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("修改状态失败 (" + m.DisplayName + "): " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        void UpdateStatus()
        {
            int en = allMods.Count(m => m.Enabled);
            lblStatus.Text = string.Format("共 {0} 个模组  |  已启用 {1}  |  已禁用 {2}  |  分组 {3}  |  预设 {4}",
                allMods.Count, en, allMods.Count - en, config.Groups.Count, config.Presets.Count);
        }

        void UpdateDetailsPanel()
        {
            FlushNoteSave();
            suppressGroupCheck = true;
            suppressNoteChange = true;
            clbModGroups.Items.Clear();

            if (lvMods.SelectedItems.Count == 0)
            {
                currentDetailMod = null;
                lblDetailTitle.Text = "未选中模组";
                lblDetailMeta.Text = "";
                txtNote.Text = "";
                txtNote.Enabled = false;
                txtDescription.Text = "";
                btnOpenFolder.Enabled = false;
                btnOpenWorkshop.Enabled = false;
                clbModGroups.Enabled = false;
                suppressNoteChange = false;
                suppressGroupCheck = false;
                return;
            }

            var m = (ModInfo)lvMods.SelectedItems[0].Tag;
            currentDetailMod = m;
            lblDetailTitle.Text = m.DisplayName;
            lblDetailMeta.Text = string.Format("文件夹: {0}\r\n版本: {1}    工坊 ID: {2}",
                m.FolderName,
                string.IsNullOrEmpty(m.Version) ? "-" : m.Version,
                string.IsNullOrEmpty(m.WorkshopId) ? "本地模组" : m.WorkshopId);
            txtNote.Text = GetModNote(m.FolderName);
            txtNote.Enabled = true;
            txtDescription.Text = string.IsNullOrEmpty(m.Description) ? "（无说明）" : m.Description;
            btnOpenFolder.Enabled = true;
            btnOpenWorkshop.Enabled = !string.IsNullOrEmpty(m.WorkshopId);
            clbModGroups.Enabled = true;

            foreach (var g in config.Groups.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                bool inGrp = config.Groups[g].Contains(m.FolderName, StringComparer.OrdinalIgnoreCase);
                clbModGroups.Items.Add(g, inGrp);
            }
            suppressNoteChange = false;
            suppressGroupCheck = false;
        }

        void ClbModGroups_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (suppressGroupCheck || lvMods.SelectedItems.Count == 0) return;
            string grp = clbModGroups.Items[e.Index].ToString();
            bool add = e.NewValue == CheckState.Checked;
            var targets = lvMods.SelectedItems.Cast<ListViewItem>().Select(li => (ModInfo)li.Tag).ToList();
            SetModsInGroup(targets, grp, add);
            BeginInvoke((Action)(() =>
            {
                PopulateGroupsList();
                PopulateModList();
            }));
        }

        void SetModsInGroup(IEnumerable<ModInfo> mods, string grp, bool add)
        {
            if (!config.Groups.ContainsKey(grp)) return;
            var list = config.Groups[grp];
            foreach (var m in mods)
            {
                list.RemoveAll(x => x.Equals(m.FolderName, StringComparison.OrdinalIgnoreCase));
                if (add) list.Add(m.FolderName);
            }
            SaveConfig();
        }

        void BuildContextMenu(object sender, System.ComponentModel.CancelEventArgs e)
        {
            ctxMod.Items.Clear();
            if (lvMods.SelectedItems.Count == 0) { e.Cancel = true; return; }
            var selected = lvMods.SelectedItems.Cast<ListViewItem>().Select(li => (ModInfo)li.Tag).ToList();

            ctxMod.Items.Add("启用所选", null, (s, ev) =>
            {
                if (!EnsureGameClosed()) return;
                foreach (var m in selected) WriteModState(m, true);
                PopulateGroupsList(); PopulateModList(); UpdateStatus();
            });
            ctxMod.Items.Add("禁用所选", null, (s, ev) =>
            {
                if (!EnsureGameClosed()) return;
                foreach (var m in selected) WriteModState(m, false);
                PopulateGroupsList(); PopulateModList(); UpdateStatus();
            });

            if (config.Groups.Count > 0)
            {
                ctxMod.Items.Add(new ToolStripSeparator());
                var addMenu = new ToolStripMenuItem("加入分组");
                var remMenu = new ToolStripMenuItem("移出分组");
                foreach (var g in config.Groups.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
                {
                    string grpName = g;
                    addMenu.DropDownItems.Add(grpName, null, (s, ev) =>
                    {
                        SetModsInGroup(selected, grpName, true);
                        PopulateGroupsList(); PopulateModList(); UpdateDetailsPanel();
                    });
                    remMenu.DropDownItems.Add(grpName, null, (s, ev) =>
                    {
                        SetModsInGroup(selected, grpName, false);
                        PopulateGroupsList(); PopulateModList(); UpdateDetailsPanel();
                    });
                }
                ctxMod.Items.Add(addMenu);
                ctxMod.Items.Add(remMenu);
            }

            if (selected.Count == 1)
            {
                ctxMod.Items.Add(new ToolStripSeparator());
                ctxMod.Items.Add("编辑自定义备注...", null, (s, ev) => EditSelectedModNote());
                ctxMod.Items.Add("打开模组目录", null, (s, ev) => OpenSelectedFolder());
                if (!string.IsNullOrEmpty(selected[0].WorkshopId))
                    ctxMod.Items.Add("打开创意工坊页面", null, (s, ev) => OpenSelectedWorkshop());
            }
        }

        string PromptText(string title, string prompt, string defaultValue)
        {
            using (var f = new Form
            {
                Text = title,
                Size = new Size(360, 145),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                Font = Font
            })
            {
                var lbl = new Label { Text = prompt, Left = 12, Top = 12, Width = 320, AutoSize = true };
                var tb = new TextBox { Text = defaultValue ?? "", Left = 12, Top = 36, Width = 320 };
                var ok = new Button { Text = "确定", Left = 176, Top = 68, Width = 75, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "取消", Left = 257, Top = 68, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        void CreateGroup()
        {
            string name = PromptText("新建分组", "请输入分组名称（如：基础必开、明日方舟、二次元美化）:", "");
            if (string.IsNullOrEmpty(name)) return;
            if (config.Groups.ContainsKey(name))
            {
                MessageBox.Show("分组已存在。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            config.Groups[name] = new List<string>();
            activeGroupKey = name;
            SaveConfig();
            PopulateGroupsList();
            PopulateModList();
            UpdateStatus();
            UpdateDetailsPanel();
        }

        void RenameGroup()
        {
            if (!IsCustomGroupSelected())
            {
                MessageBox.Show("请先在左侧选中一个自定义分组。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string old = activeGroupKey;
            string name = PromptText("重命名分组", "请输入新的分组名称:", old);
            if (string.IsNullOrEmpty(name) || name == old) return;
            if (config.Groups.ContainsKey(name))
            {
                MessageBox.Show("该名称已被使用。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            config.Groups[name] = config.Groups[old];
            config.Groups.Remove(old);
            activeGroupKey = name;
            SaveConfig();
            PopulateGroupsList();
            PopulateModList();
            UpdateDetailsPanel();
        }

        void DeleteGroup()
        {
            if (!IsCustomGroupSelected())
            {
                MessageBox.Show("请先在左侧选中一个自定义分组。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show("确定删除分组「" + activeGroupKey + "」？（不会删除模组文件）", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            config.Groups.Remove(activeGroupKey);
            activeGroupKey = GroupAll;
            SaveConfig();
            PopulateGroupsList();
            PopulateModList();
            UpdateStatus();
            UpdateDetailsPanel();
        }

        void ApplyGroupAction(bool enable, bool exclusive)
        {
            if (!IsCustomGroupSelected())
            {
                MessageBox.Show("请先在左侧选中一个自定义分组。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!EnsureGameClosed()) return;
            var set = new HashSet<string>(config.Groups[activeGroupKey], StringComparer.OrdinalIgnoreCase);
            foreach (var m in allMods)
            {
                bool inGrp = set.Contains(m.FolderName);
                if (exclusive)
                    WriteModState(m, inGrp);
                else if (inGrp)
                    WriteModState(m, enable);
            }
            PopulateGroupsList();
            PopulateModList();
            UpdateStatus();
        }

        void SetAllMods(bool enable)
        {
            if (!EnsureGameClosed()) return;
            foreach (var m in allMods) WriteModState(m, enable);
            PopulateGroupsList();
            PopulateModList();
            UpdateStatus();
        }

        void SavePreset()
        {
            string name = PromptText("保存预设方案", "将当前已启用的模组保存为预设名称:", "");
            if (string.IsNullOrEmpty(name)) return;
            config.Presets[name] = allMods.Where(m => m.Enabled).Select(m => m.FolderName).ToList();
            SaveConfig();
            PopulatePresetsList();
            lstPresets.SelectedItem = name;
            UpdateStatus();
        }

        void ApplyPreset()
        {
            string name = lstPresets.SelectedItem as string;
            if (string.IsNullOrEmpty(name) || !config.Presets.ContainsKey(name))
            {
                MessageBox.Show("请先选中一个预设。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!EnsureGameClosed()) return;
            var set = new HashSet<string>(config.Presets[name], StringComparer.OrdinalIgnoreCase);
            foreach (var m in allMods) WriteModState(m, set.Contains(m.FolderName));
            PopulateGroupsList();
            PopulateModList();
            UpdateStatus();
        }

        void DeletePreset()
        {
            string name = lstPresets.SelectedItem as string;
            if (string.IsNullOrEmpty(name)) return;
            if (MessageBox.Show("确定删除预设「" + name + "」？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            config.Presets.Remove(name);
            SaveConfig();
            PopulatePresetsList();
            UpdateStatus();
        }

        void ExportPresets()
        {
            FlushNoteSave();
            using (var dlg = new SaveFileDialog { Filter = "JSON 文件 (*.json)|*.json", FileName = "isaac-presets.json" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, json.Serialize(new { Groups = config.Groups, Presets = config.Presets, Notes = config.Notes }), new UTF8Encoding(false));
                MessageBox.Show("已导出分组、预设与备注。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void ImportPresets()
        {
            using (var dlg = new OpenFileDialog { Filter = "JSON 文件 (*.json)|*.json" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var data = json.Deserialize<AppConfig>(File.ReadAllText(dlg.FileName, Encoding.UTF8));
                    if (data != null && data.Groups != null)
                        foreach (var kv in data.Groups) config.Groups[kv.Key] = kv.Value ?? new List<string>();
                    if (data != null && data.Presets != null)
                        foreach (var kv in data.Presets) config.Presets[kv.Key] = kv.Value ?? new List<string>();
                    if (data != null && data.Notes != null)
                        foreach (var kv in data.Notes)
                            if (!string.IsNullOrWhiteSpace(kv.Value)) config.Notes[kv.Key] = kv.Value.Trim();
                    SaveConfig();
                    PopulateGroupsList();
                    PopulatePresetsList();
                    PopulateModList();
                    UpdateStatus();
                    UpdateDetailsPanel();
                    MessageBox.Show("已合并导入分组、预设与备注。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导入失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void TriggerConflictCheck()
        {
            ShowConflictCheck();
        }

        void ShowConflictCheck()
        {
            var owners = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in allMods.Where(x => x.Enabled))
            {
                foreach (var sub in new[] { "resources", "resources-dlc3", "resources-repentogon" })
                {
                    string folder = Path.Combine(m.FullPath, sub);
                    if (!Directory.Exists(folder)) continue;
                    foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    {
                        string rel = file.Substring(folder.Length + 1);
                        if (!rel.StartsWith(@"font\", StringComparison.OrdinalIgnoreCase)
                            && !rel.StartsWith(@"gfx\ui\", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (!owners.ContainsKey(rel)) owners[rel] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        owners[rel].Add(m.DisplayName);
                    }
                }
            }

            var sb = new StringBuilder();
            int conflicts = 0;
            foreach (var kv in owners.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (kv.Value.Count < 2) continue;
                conflicts++;
                sb.AppendLine(kv.Key + "  ==>  " + string.Join(", ", kv.Value));
            }

            using (var f = new Form { Text = string.Format("资源冲突检查（font / gfx\\ui）- 发现 {0} 处同路径重叠", conflicts), Size = new Size(760, 480), StartPosition = FormStartPosition.CenterParent, Font = Font })
            {
                var tb = new TextBox
                {
                    Dock = DockStyle.Fill,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Both,
                    WordWrap = false,
                    Text = conflicts == 0 ? "当前启用的模组在 font/ 和 gfx\\ui/ 下没有同路径文件重叠。" : sb.ToString()
                };
                f.Controls.Add(tb);
                f.ShowDialog(this);
            }
        }

        void OpenSelectedFolder()
        {
            if (lvMods.SelectedItems.Count == 0) return;
            var m = (ModInfo)lvMods.SelectedItems[0].Tag;
            if (Directory.Exists(m.FullPath)) Process.Start("explorer.exe", "\"" + m.FullPath + "\"");
        }

        void OpenSelectedWorkshop()
        {
            if (lvMods.SelectedItems.Count == 0) return;
            var m = (ModInfo)lvMods.SelectedItems[0].Tag;
            if (!string.IsNullOrEmpty(m.WorkshopId))
                Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=" + m.WorkshopId);
        }

        void LaunchGame()
        {
            if (string.IsNullOrEmpty(config.LauncherPath) || !File.Exists(config.LauncherPath))
            {
                using (var dlg = new OpenFileDialog { Filter = "可执行文件 (*.exe)|*.exe", Title = "选择 REPENTOGONLauncherZH.exe 或 REPENTOGONLauncher.exe" })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    config.LauncherPath = dlg.FileName;
                    SaveConfig();
                }
            }
            Process.Start(new ProcessStartInfo(config.LauncherPath) { WorkingDirectory = Path.GetDirectoryName(config.LauncherPath) });
        }
    }
}
