# NightScreenViewer

![website image](./img/nsv_logo.png) 
---
**NightScreenViewer** 是一款旨在提升多显示器体验的工具。当指定的应用程序在主显示器上进入全屏模式时，NightScreenViewer 会自动调暗辅助屏幕。此工具旨在在游戏、观影或专注工作等任务期间，最大限度地减少干扰并减轻眼睛疲劳。

用户可以根据个人喜好自定义辅助屏幕上遮罩的透明度。NightScreenViewer 是为 Windows 平台开发的，使用 JavaScript和C# 编写，利用 Windows API 来检测全屏应用程序并高效管理屏幕遮罩。对于使用多显示器并寻求无缝、无干扰观看体验的用户来说，这是一个理想的项目。

**NightScreenViewer** is a utility designed to enhance the multi-monitor experience by automatically dimming secondary screens when a specific application is running in full-screen mode on the primary monitor. This tool aims to minimize distractions and reduce eye strain during tasks such as gaming, movie watching, or focused work sessions.
     
Users can customize the opacity of the darkening overlay on the secondary screens to suit their preferences. Built for the Windows platform using JavaScript and C#, NightScreenViewer leverages Windows APIs to detect full-screen applications and manage screen overlays efficiently. This project is ideal for users who utilize multiple monitors and seek a seamless and distraction-free viewing experience.    

#### **[中文说明](README_zh.md)** 

## 功能特点

- **自动检测**：检测主显示器上的程序，全屏时或使用时自动启动；每个程序可以指定自己的模式（变暗 / 镜像 / 剧场 / 不触发）。
- **可调透明度**：用户可以调整应用于辅助屏幕的暗遮罩的透明度，以确保舒适和可见性。
- **聚焦切换遮罩层级**：在遮罩模式下，如果用户聚焦的软件界面处于遮罩下方，则会自动调整优先级；当用户的聚焦重新回到主屏幕时候，则将遮罩的层级调至最先。  
- **手动模式**：用户可以手动打开并关闭和调整暗遮罩。
- **沉浸模式**：当用户处于沉浸模式的时候，系统会实时捕捉主屏幕上面的画面，并在进行一定的模糊处理之后取代主屏幕左右两边的显示屏上的遮罩，达到模拟环境光影的效果。同时前端不会允许用户更改不透明度，直到取消沉浸模式。

## Features

- **Automatic Detection**: Starts when an app on the primary monitor is full-screen, or simply in use. Each app can have its own mode (dim / mirror / theater / never).
- **Adjustable Opacity**: Users can adjust the opacity of the dark overlay applied to secondary screens to ensure comfort and visibility according to their preferences.
- **Automatic Switch Overlay Level**: In overlay mode, if the user focuses on a software interface that is beneath the overlay, the priority will be automatically adjusted; when the user's focus returns to the primary screen, the overlay's level will be adjusted to the forefront.  
- **Best user experience**: Always trying to do better.
- **Mirror Mode**：When the user is in immersion mode, the system will capture the screen on the primary monitor in real-time and replace the overlays on the displays on the left and right sides of the primary screen with a blurred version of the captured image. This creates a simulated ambient lighting effect. Additionally, the frontend will not allow the user to change the opacity until immersion mode is disabled.  

![website image](./img/nsv.png) 

## 开发计划

#### *版本 - 0.1.7.25.24*
- 前端 UIUX √  
- 基础框架创建 √

#### *版本 - 0.1.7.26.24*
- 实现了基础功能，用户可以手动开启和关闭遮罩模式 √
- 开启和关闭以及调整遮罩时的动画效果 √
- 后端代码规整 √
- 前端防抖处理，优化更改不透明度时向后端发送的请求频率 √
- 用户聚焦于其他窗口时，哪怕开启了遮罩也会将用户聚焦的窗体向上调，优化用户使用体验 √
- 后端可以检测当前聚焦的窗口是否位于主屏幕而更新遮罩的窗体是否位于最前端 √

#### *版本 - 0.1.7.27.24*
- 实现了自动检测全屏的功能 √
- 全屏状态下自动启动黑屏模式 √
- 退出全屏或者聚焦的软件不是全屏的时候会退出黑屏模式 √
- 手动关闭或者开启黑屏模式会关闭自动模式防止逻辑冲突 √
- UI优化：按钮更新，滑动块不同颜色的区分 √

#### *版本 - 0.1.7.31.24*
- 加入了镜像模式的前端组件 √
- UI优化：按钮重新设计，前端更新 √

#### *版本 - 1.1.0（12.27.26）*
- 触发调暗的应用程序列表：任意全屏应用 / 仅列表内 / 排除列表内，可设为“获得焦点即触发” √
- 每块副屏可单独停用或设置不透明度 √
- 图形化设置页面，所有设置自动保存 √
- 全局快捷键，可在设置中修改 √
- 状态变化动画改为按时间平滑过渡，时长可调 √
- 镜像模式与剧场模式完成 √
- 修复混合缩放多屏下遮罩尺寸错误、退出后遮罩残留、自动模式漏判等问题 √

#### *版本 - 1.2.0（12.27.26）*
- 每个程序可指定模式，全屏或窗口状态都能触发 √
- 全新界面，支持中文和英文 √
- 主屏右上角通知 √
- 降低资源占用：托盘待机内存减少约三分之二，画面静止时光效不再重绘 √
- 打包后自动清理旧版本 √

#### *版本 - 1.3.0（12.27.26）*
- 镜像模式可调整模糊强度 √
- 开启更顺滑：遮罩窗口提前备好，光效从暗处渐渐亮起 √

#### *版本 - 1.4.1（12.27.26）*
- 镜像 / 剧场模式下，没有光效的副屏变成纯黑 √

### 整体开发

1. **阶段 1：设置和初步测试**
   - 设置项目存储库和基本项目结构。√ 7.25
   - 实现检测全屏应用程序的核心功能。 √ 7.27
   - 创建一个可以覆盖辅助屏幕的基本遮罩窗口。√ 7.26
   - 实现系统托盘集成功能，以便轻松访问和调整。√ 7.25

2. **阶段 2：功能增强**
   - 开发调整遮罩透明度的功能。√ 7.26
   - 实现管理触发遮罩的应用程序列表的功能。 √ 12.27.26
   - 快捷键功能。 √ 12.27.26
   - 开发镜像模式。 √ 12.27.26

3. **阶段 3：GUI 开发**
   - 设计并实现一个图形用户界面，允许用户轻松配置应用程序设置。 √ 12.27.26

4. **阶段 4：测试和文档**
   - 准备用户文档和设置指南。 √ 12.27.26

## Development Plan

#### *Version - 0.1.7.25.24*
- FrontEnd UIUX √  
- Frame √

#### *Version - 0.1.7.26.24*
- Implemented basic functionality, allowing users to manually enable and disable the overlay mode √
- Animation effects for enabling, disabling, and adjusting the overlay √
- Backend code organized √
- Frontend debounce processing to optimize the frequency of requests sent to the backend when changing opacity √
- When users focus on other windows, the focused window is brought to the front even if the overlay is enabled, improving user experience √
- The backend can detect if the currently focused window is on the primary screen and update whether the overlay window is at the forefront √

#### *Version - 0.1.7.27.24*
- Implemented automatic fullscreen detection √
- Automatically enable blackout mode when in fullscreen √
- Exit blackout mode when exiting fullscreen or when the focused software is not in fullscreen √
- Manually turning off or on blackout mode will disable automatic mode to prevent logical conflicts √
- UI optimization: button update, different color distinction for slider √

#### *Version - 0.1.7.31.24*
- Added frontend components for mirror mode √
- UI Optimization: Redesigned buttons, frontend update √

#### *Version - 1.1.0 (12.27.26)*
- App list for auto mode: any full-screen app / only listed apps / all except listed apps, optionally triggered by focus alone √
- Each secondary screen can be excluded or given its own opacity √
- Settings page, with everything saved automatically √
- Global hotkeys, configurable in the settings √
- Time-based fade animation with adjustable duration √
- Mirror mode and theater mode finished √
- Fixed wrong overlay size with mixed display scaling, overlays left behind after exit, and missed full-screen changes in auto mode √

#### *Version - 1.2.0 (12.27.26)*
- Each app can have its own mode, triggered full-screen or windowed √
- New interface in English and Chinese √
- Notifications at the top right of the primary screen √
- Lower resource usage: about two thirds less memory in the tray, and glow effects stop redrawing while the picture is still √
- Older builds are removed after packaging √

#### *Version - 1.3.0 (12.27.26)*
- Adjustable blur strength in mirror mode √
- Smoother start: overlay windows are prepared in advance and the glow rises out of the dark √

#### *Version - 1.4.0 (12.27.26)*
- Stream Deck plugin: a dial for the dimming level, keys for Dim / Mirror / Theater √
- `--hidden` starts the app in the tray only √

#### *Version - 1.4.1 (12.27.26)*
- Screens without a glow turn fully black in mirror and theater mode √

#### *Version - 1.4.2 (12.27.26)*
- The dial adjusts the glow brightness in Mirror / Theater mode; sans-serif text on the touch strip √

### Over All Development

1. **Phase 1: Setup and Initial Testing**
   - Set up the project repository and basic project structure. √ 7.25
   - Implement core functionality to detect full-screen applications.  √ 7.27
   - Create a basic overlay window that can cover secondary screens. √ 7.26
   - Implement system tray integration for easy access and adjustments. √ 7.25

2. **Phase 2: Feature Enhancement**
   - Develop the feature to adjust the opacity of the overlay. √ 7.26
   - Implement the functionality to manage a list of applications that will trigger the overlay. √ 12.27.26
   - Hot-key function. √ 12.27.26
   - Mirror Mode. √ 12.27.26

3. **Phase 3: GUI Development**
   - Design and implement a graphical user interface that allows users to easily configure the application settings. √ 12.27.26
   
4. **Phase 4: Testing and Documentation**
   - Prepare user documentation and setup guides. √ 12.27.26

## 使用说明

| 功能 | 说明 |
|---|---|
| 变暗 | 副屏盖上黑色遮罩，程度可调 |
| 镜像 | 主屏画面的模糊倒影像光一样映在左右相邻的屏幕上，越远越暗，到屏幕中间基本全黑 |
| 剧场 | 只取主屏边缘的颜色，向左右相邻的屏幕横向发散，渐暗到最远端 |
| 自动 | 主屏上的程序全屏时（或使用时）启动对应的模式，离开后恢复 |
| 屏幕 | 每块副屏可以单独停用或设置变暗程度 |
| 通知 | 自动触发或使用快捷键、托盘时，在主屏右上角提示，可关闭 |

界面支持中文和英文。镜像 / 剧场模式只作用于主屏左右相邻的屏幕，亮度和镜像的模糊强度在主页调整；其余副屏变成纯黑（可在“屏幕”页停用）。

默认快捷键（可在设置页修改或停用）：

| 快捷键 | 作用 |
|---|---|
| `Ctrl+Alt+D` | 开启 / 关闭调暗 |
| `Ctrl+Alt+N` | 开启 / 关闭自动模式 |
| `Ctrl+Alt+PageUp` / `PageDown` | 更暗 / 更亮 |

关闭窗口后程序会留在系统托盘，从托盘菜单选择“退出”。设置保存在 `%APPDATA%\nightscreenviewer\settings.json`。

## 安装

需要 Windows 10 / 11、[Node.js](https://nodejs.org) 22+ 和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```bash
cd code
npm install
npm start        # 自动编译并启动后端
npm run dist     # 生成安装包到 code/dist/<版本号>，并清理旧版本
```

运行测试：

```bash
dotnet test      # 后端，在仓库根目录执行
npm test         # 前端，在 code 目录执行
```

## Usage

| Feature | What it does |
|---|---|
| Dim | Covers the secondary screens with an adjustable dark overlay |
| Mirror | A blurred reflection of the primary screen lights the near side of the screens beside it and fades to black around their middle |
| Theater | Only the edge colors of the primary screen spread sideways, fading out at the far end |
| Auto | Starts the matching mode while an app on the primary monitor is full-screen (or in use), and restores afterwards |
| Screens | Each secondary screen can be excluded or given its own dimming |
| Notifications | Shown at the top right of the primary screen for automatic changes, hotkeys and tray actions; can be turned off |

The interface is available in English and Chinese. Mirror and theater mode only affect the nearest screens left and right of the primary one, with brightness and mirror blur set on the home page. All other screens turn fully black, unless disabled on the Screens page.

Default hotkeys (change or disable them on the Settings page):

| Hotkey | Action |
|---|---|
| `Ctrl+Alt+D` | Dimming on / off |
| `Ctrl+Alt+N` | Auto mode on / off |
| `Ctrl+Alt+PageUp` / `PageDown` | Darker / lighter |

### Stream Deck

`streamdeck/build.ps1` creates `streamdeck/dist/*.streamDeckPlugin`; double-click it to install.

| Action | What it does |
|---|---|
| Dimming / glow level (dial, Stream Deck +) | Turn to adjust the dimming, starting from 0 when everything is off; turning down to 0 switches it off. In Mirror / Theater it adjusts the glow brightness instead. Press to switch dimming on / off, restoring the last level |
| Dim / Mirror / Theater (keys) | Switch the mode on or off; only one is active at a time |

If the app is not running, using an action starts it in the background (run version 1.4.0 or later once by hand first, so the plugin knows where it is).

Closing the window keeps the app in the system tray; use Quit in the tray menu to exit. Settings are stored in `%APPDATA%\nightscreenviewer\settings.json`.

## Installation

Requires Windows 10 / 11, [Node.js](https://nodejs.org) 22+ and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
cd code
npm install
npm start        # builds and starts the backend automatically
npm run dist     # creates an installer in code/dist/<version> and removes older ones
```

Running the tests:

```bash
dotnet test      # backend, from the repository root
npm test         # frontend, from the code folder
```

## 计划功能

- 可配置的触发调暗的应用程序列表。 √
- 为其他屏幕设置不同的透明度选项。 √
- 用户友好的 GUI，便于配置设置。 √
- 开启和关闭功能的快捷键。 √
- 状态变化时的动画效果。 √

## Planned Features

- Configurable list of applications that trigger the dimming. √
- Option to set different opacities for other screens. √
- User-friendly GUI for easy configuration of settings. √
- Hot-Key to turn on and turn off the feature. √
- Animation during the status change. √

## 联系方式

如需支持、功能请求或任何查询，请在 GitHub 存储库的问题跟踪器中打开一个问题，或者私聊找我。

## Contact

For support, feature requests, or any queries, please open an issue in the GitHub repository issue tracker.

