# REPENTOGON Launcher ZH（忏悔龙启动器外置汉化 + 分组模组管理器）

不修改官方 `REPENTOGONLauncher.exe` 或 DLL（完整保留官方数字签名），通过外置包装程序在运行时替换启动器窗口文案为简体中文，并内置**分组模组管理器**（自定义分组、预设方案、冲突检查）。

## 特性

- **外置无侵入汉化**：独立于官方启动器，官方更新不会覆盖汉化配置或破坏数字签名。
- **内置分组模组管理器**：启动器窗口下方自动贴合轻量工具条，点击「分组模组管理器」或「冲突检查」即可直接使用（窗口失焦/最小化时自动隐藏，不挡其他软件）。
  - 自定义分组与多标签筛选、组级一键启用/禁用/仅启此组。
  - 预设方案保存、一键切换、JSON 导入导出。
  - 扫描已启用模组在 `font\` 与 `gfx\ui\` 下的同路径覆盖冲突。
  - 直接读写原生 `disable.it`，内置 `isaac-ng.exe` 运行检测防止游戏中误改。
- **参数透传**：支持 Steam 启动项 `--isaac=%command%`，也支持单独传 `--mod-manager` 直接打开分组管理器。
- **词表外置**：翻译词表位于 `labels.json`，可随时自行补充或修改，重启生效。

## 使用方法

1. 运行 `build.ps1` 编译单文件 `REPENTOGONLauncherZH.exe`（使用 Windows 自带 .NET Framework 4.x `csc.exe`，无需安装 Visual Studio）：

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```

2. 将 `REPENTOGONLauncherZH.exe` 和 `labels.json` 放到官方启动器所在目录（或单独目录并创建 `launcher.txt` 写入官方 `REPENTOGONLauncher.exe` 的完整路径，也可通过环境变量 `REPENTOGON_LAUNCHER` 指定）。

3. 直接运行 `REPENTOGONLauncherZH.exe`；或传 `--mod-manager` 仅打开分组模组管理器；或在 Steam 中将以撒的结合启动项改为：

   ```text
   "你的路径\REPENTOGONLauncherZH.exe" --isaac=%command%
   ```

4. 如需脚本自动等待 Steam 退出后切换启动项，可使用 `Steam.ps1`（修改前自动在同目录备份 `localconfig.vdf`）：

   ```powershell
   pwsh -NoProfile -File .\Steam.ps1 `
     -LocalConfigPath "C:\Steam\userdata\<你的SteamID>\config\localconfig.vdf" `
     -OfficialLauncher "C:\path\to\REPENTOGONLauncher.exe" `
     -ZhLauncher "C:\path\to\REPENTOGONLauncherZH.exe"
   ```

   加 `-Undo` 参数可一键恢复原启动项。

## 已知限制

- 下拉列表项、日志输出以及官方未来版本新增的英文文案可能仍为英文，可在 `labels.json` 中补充对应词条。
- 在同目录新建空文件 `audit.on` 可开启调试日志（输出到 `audit.txt`）。
- 在分组管理器切换启用状态后，如果官方启动器自带的「模组管理器」窗口正开着，需要关闭重开才能刷新列表。
