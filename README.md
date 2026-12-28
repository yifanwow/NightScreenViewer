<div align="center">

<img src="img/nsv_logo.png" alt="NightScreenViewer logo" width="100%">

# NightScreenViewer

**Your main screen in focus. The others step back, or glow along with it.**<br>
**主屏专注当下，副屏退到暗处，或随画面一起发光。**

### [Download · 下载](https://github.com/yifanwow/NightScreenViewer/releases/latest)

[Website & live demo · 官网与在线体验](https://nsv.yifanovo.com) · [纯中文版](README_zh.md) · [Changelog · 更新记录](CHANGELOG.md)

Windows 10 / 11 · English & 中文

</div>

NightScreenViewer (NSV) is for desks with more than one monitor. When you start a game, a film or focused work on the main screen, it dims the other screens or fills them with light from the picture, and brings everything back afterwards.

NightScreenViewer（NSV）为多屏桌面而做。在主屏玩游戏、看电影或专心工作时，它把其他屏幕调暗，或者让画面的光延伸过去；离开后，一切恢复原样。

<a href="https://nsv.yifanovo.com"><img src="docs/images/hero-en.webp" alt="NightScreenViewer: dim the sides, keep watching" width="100%"></a>

## Three modes · 三种模式

<a href="https://nsv.yifanovo.com"><img src="docs/images/demo.webp" alt="Switching from off to Dim, Theater and Mirror" width="100%"></a>

### Dim · 变暗

Everything stays where it is, just darker. You choose how dark, for all screens or for each one.<br>
窗口都在原处，只是暗下来。变暗程度可以统一调，也可以每块屏单独调。

<img src="docs/images/mode-dim.webp" alt="Dim mode: the side screens are darkened" width="100%">

### Mirror · 镜像

A blurred reflection of the main screen that fades to black with distance. Brightness and blur are adjustable.<br>
主屏画面的模糊倒影，离主屏越远越暗。亮度和模糊强度都可以调。

<img src="docs/images/mode-mirror.webp" alt="Mirror mode: a blurred reflection of the game on both side screens" width="100%">

### Theater · 剧场

Only the colors at the edges of the picture spill over, like light on a wall.<br>
只取画面边缘的颜色向两侧晕开，像光落在墙上。

<img src="docs/images/mode-theater.webp" alt="Theater mode: edge colors spread across both side screens" width="100%">

Mirror and Theater light up the screens directly left and right of the main one. Any further screens turn fully black, and screens you exclude are left alone.<br>
镜像和剧场点亮主屏左右相邻的屏幕，更远的屏幕变成纯黑，停用的屏幕保持原样。

## Starts by itself · 自动触发

Give each app its own modes: one for full screen, and one for when you use it in a window. Leave the app and your desktop returns.<br>
每个程序都可以有自己的模式，全屏时和窗口使用时分别设置。离开程序，桌面随即恢复。

<img src="docs/images/app-auto-en.webp" alt="Auto page: each app has one mode for full screen and one for windows" width="100%">

## A look inside · 软件界面

| English | 中文 |
|:---:|:---:|
| <img src="docs/images/app-home-en.webp" alt="Home page with the three modes"> | <img src="docs/images/app-home-zh.webp" alt="主页：三种模式"> |
| <img src="docs/images/app-screens-en.webp" alt="Screens page with per-screen dimming"> | <img src="docs/images/app-screens-zh.webp" alt="屏幕页：每块屏单独设置"> |
| <img src="docs/images/app-settings-en.webp" alt="Settings page with language, notifications and hotkeys"> | <img src="docs/images/app-settings-zh.webp" alt="设置页：语言、通知和快捷键"> |

- **Stays out of the way · 不打扰操作**<br>Overlays are click-through and never take focus. Click a window on a side screen and it comes out from under the dimming.<br>遮罩可以直接点穿，不抢焦点。点一下副屏上的窗口，它就会浮到遮罩上面。
- **Remembers your setup · 记住你的设置**<br>Every setting is saved. Manual dimming always starts off, so your screens never open black.<br>所有参数自动保存。手动调暗每次启动时都是关闭的，不会一打开就黑屏。
- **Light in the tray · 安静待在托盘**<br>Closing the window frees its memory, and glow effects stop redrawing while the picture is still.<br>关闭窗口就释放界面占用的内存，画面静止时光效停止重绘。
- **Tells you what changed · 变化有提示**<br>A short notification at the top right of the main screen, which you can turn off.<br>模式切换时在主屏右上角短暂提示，可以关闭。

## Hotkeys · 快捷键

| Keys · 按键 | Action · 作用 |
|---|---|
| `Ctrl` `Alt` `D` | Dimming on / off · 开启 / 关闭调暗 |
| `Ctrl` `Alt` `N` | Auto mode on / off · 开启 / 关闭自动模式 |
| `Ctrl` `Alt` `PageUp` / `PageDown` | Darker / lighter · 更暗 / 更亮 |

All of them can be changed or disabled in the settings.<br>
都可以在设置里修改或停用。

## Stream Deck

<img src="docs/images/stream-deck.webp" alt="Stream Deck key icons for Dim, Mirror and Theater, with Mirror on" width="100%">

One key per mode, plus a combined key: short press for Theater, long press for Mirror. On Stream Deck +, the dial sets the dimming level, or the glow brightness in Mirror and Theater, and a press turns dimming on or off. If NSV is not running, it starts in the tray.<br>
三种模式各有一个按键；另有一个合并按键，短按开关剧场，长按开关镜像。在 Stream Deck + 上，旋钮调整变暗程度，镜像和剧场时调整光效亮度，按下则开关调暗。NSV 没有运行时，会自动在托盘启动。

Run NSV once, then download the `.streamDeckPlugin` file from [Releases](https://github.com/yifanwow/NightScreenViewer/releases/latest) and double-click it.<br>
先运行一次 NSV，再从[发布页](https://github.com/yifanwow/NightScreenViewer/releases/latest)下载 `.streamDeckPlugin` 文件，双击安装。

## Install · 安装

Download and run `NightScreenViewer-Setup` from [Releases](https://github.com/yifanwow/NightScreenViewer/releases/latest). It is not code-signed yet, so Windows may show a SmartScreen warning.<br>
从[发布页](https://github.com/yifanwow/NightScreenViewer/releases/latest)下载并运行 `NightScreenViewer-Setup`。安装包还没有代码签名，Windows 可能会弹出 SmartScreen 提示。

Closing the window keeps NSV in the tray. To exit, use **Quit** in the tray menu.<br>
关闭窗口后 NSV 会留在托盘，从托盘菜单选**退出**才会结束。

<details>
<summary>Build from source · 从源码构建</summary>

You need [Node.js](https://nodejs.org) 22+ and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).<br>
需要 [Node.js](https://nodejs.org) 22+ 和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```bash
git clone https://github.com/yifanwow/NightScreenViewer.git
cd NightScreenViewer/code
npm install
npm start          # build and run · 编译并运行
npm run dist       # create an installer · 生成安装包（code/dist/<version>）
```

- `code/`: Electron interface · Electron 界面
- `backend/`: C# engine for overlays, screen capture and app detection · C# 后端，负责遮罩、抓屏和程序检测
- `streamdeck/`: Stream Deck plugin, built with `build.ps1` · Stream Deck 插件，用 `build.ps1` 生成
- Settings · 设置文件: `%APPDATA%\nightscreenviewer\settings.json`
- Tests · 测试: `dotnet test` in the repository root · 仓库根目录, `npm test` in `code` · `code` 目录

</details>

## Feedback · 反馈

Found a problem or have an idea? [Open an issue](https://github.com/yifanwow/NightScreenViewer/issues).<br>
遇到问题或有想法，欢迎[提交 Issue](https://github.com/yifanwow/NightScreenViewer/issues)。

<div align="center">

Made by [Yifan Yu](https://yifanovo.com)

</div>
