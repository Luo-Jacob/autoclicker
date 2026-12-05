# AutoClicker

> 由 **Luo-Jacob** 制作 · <https://github.com/Luo-Jacob/autoclicker> · MIT License

基于 **VB.NET (WPF)** + **C11 (`autoclicker_core.dll`)** 架构的 Windows 物理级鼠标/键盘连点器与自动化工作台。

## 核心特性

- **双层原生架构**：表层使用 `.NET 10` VB.NET WPF（无边框圆角、滑动胶囊标签、ToggleSwitch 动效、主题色平滑过渡、半透明磨砂背景图、实时运行日志抽屉、置顶迷你悬浮窗）；底层使用纯 C + Win32 API 编译为原生 DLL，通过 `SendInput` 实现物理级输入注入。
- **基础点击（并行多动作）**：单个热键同时启动一组独立计时的动作，支持毫秒间隔、`CPS`、时间窗随机频率、按住连点（Hold 模式）与切换启停（Toggle 模式）。
- **节点循环（顺序流程）**：支持多轮循环 × 多节点顺序执行、节点列表鼠标拖拽排序、单节点上限时间、轮间等待，以及一键「录制宏」自动生成流程（支持拖拽与组合键合并）。
- **丰富的动作类型**：鼠标左/中/右键、双击、侧键 `X1`/`X2`、滚轮上/下、移动光标、平滑拖拽、键盘组合键（最多 5 键同时按下）。
- **精准控制与防误触**：
  - **编号坐标库 & 跨屏高 DPI 拾取器**：全屏十字准星拾取坐标与屏幕像素颜色。
  - **目标窗口限定**：仅在指定进程/窗口处于前台时注入，切屏自动暂停。
  - **屏幕像素颜色触发**：等待指定坐标变成目标 `#RRGGBB` 颜色后再执行。
  - **三重急停 & 一键提权**：可配置主急停热键（默认 `Ctrl+Alt+K`）、备用 `Ctrl+Alt+F12`、UI/悬浮窗急停，支持管理员权限检测与一键提权重启。
- **类 C 伪代码脚本工作台**：内置 C 语言沙盒解释器（`int` / `for` / `while` / `if else` / `break` / `continue`、`left` / `right` / `middle` / `dblclick` / `move` / `drag` / `wheel` / `keyboard` / `hotkey` / `pause` / `pixel` / `rand` / `mouse` / `point` / `stopped`），支持行号同步滚动、函数签名提示与语法定位。

## 构建与发布

需要 **.NET 10 SDK** 与 **Visual Studio C++ 构建工具 (`cl.exe`)**：

```bat
build.bat      :: 编译 C 核心 DLL 与 VB.NET WPF 程序
publish.bat    :: 单文件打包至 dist\AutoClicker.exe 并同步拷贝到桌面
```

命令行自测：

```bat
dist\AutoClicker.exe --selftest
```

## 开源协议

[MIT License](LICENSE)
