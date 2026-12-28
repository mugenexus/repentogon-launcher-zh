# REPENTOGON Launcher ZH（忏悔龙启动器外置汉化）

不修改官方 `REPENTOGONLauncher.exe` 或 DLL（完整保留官方数字签名），通过外置包装程序在运行时替换启动器窗口的标题、按钮与标签为简体中文。

## 特性

- 独立于官方启动器，官方更新不会覆盖汉化配置。
- 原样透传所有命令行参数（支持 Steam 启动项 `--isaac=%command%`）。
- 翻译词表外置于 `labels.json`，可随时自行补充或修改，重启生效。
- 启动器退出后约 9 秒自动结束，不常驻后台。

## 使用方法

1. 运行 `build.ps1` 编译 `REPENTOGONLauncherZH.exe`（使用 Windows 自带 .NET Framework 4.x `csc.exe`，无需安装 Visual Studio）：

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```

2. 将 `REPENTOGONLauncherZH.exe` 和 `labels.json` 放到官方启动器所在目录（或单独目录并创建 `launcher.txt` 写入官方 `REPENTOGONLauncher.exe` 的完整路径，也可通过环境变量 `REPENTOGON_LAUNCHER` 指定）。

3. 直接运行 `REPENTOGONLauncherZH.exe`，或在 Steam 中将以撒的结合启动项改为：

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
