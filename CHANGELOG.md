# Changelog · 更新记录

[English](#english) · [中文](#中文)

## English

### 1.4.4 (12.28.26)
- New installer: choose the folder, Start menu and desktop shortcuts, and whether to start with Windows √
- New program icon that is easy to see on light and dark backgrounds √

### 1.4.3 (12.28.26)
- Mirror mode is much clearer at low blur: 0% shows a sharp reflection, and every step of the slider makes a difference √
- Mirror and theater are drawn entirely on the graphics card: less CPU use than 1.4.2, with a clearer picture √
- Each app has separate modes for full screen and for use in a window; existing settings are converted √
- Clearer tray icon that follows the light or dark taskbar √

### 1.4.2 (12.27.26)
- The dial adjusts the glow brightness in Mirror / Theater mode; sans-serif text on the touch strip √

### 1.4.1 (12.27.26)
- Screens without a glow turn fully black in mirror and theater mode √

### 1.4.0 (12.27.26)
- Stream Deck plugin: a dial for the dimming level, keys for Dim / Mirror / Theater √
- `--hidden` starts the app in the tray only √

### 1.3.0 (12.27.26)
- Adjustable blur strength in mirror mode √
- Smoother start: overlay windows are prepared in advance and the glow rises out of the dark √

### 1.2.0 (12.27.26)
- Each app can have its own mode, triggered full-screen or windowed √
- New interface in English and Chinese √
- Notifications at the top right of the primary screen √
- Lower resource usage: about two thirds less memory in the tray, and glow effects stop redrawing while the picture is still √
- Older builds are removed after packaging √

### 1.1.0 (12.27.26)
- App list for auto mode: any full-screen app / only listed apps / all except listed apps, optionally triggered by focus alone √
- Each secondary screen can be excluded or given its own opacity √
- Settings page, with everything saved automatically √
- Global hotkeys, configurable in the settings √
- Time-based fade animation with adjustable duration √
- Mirror mode and theater mode finished √
- Fixed wrong overlay size with mixed display scaling, overlays left behind after exit, and missed full-screen changes in auto mode √

### 0.1.7.31.24
- Added frontend components for mirror mode √
- UI Optimization: Redesigned buttons, frontend update √

### 0.1.7.27.24
- Implemented automatic fullscreen detection √
- Automatically enable blackout mode when in fullscreen √
- Exit blackout mode when exiting fullscreen or when the focused software is not in fullscreen √
- Manually turning off or on blackout mode will disable automatic mode to prevent logical conflicts √
- UI optimization: button update, different color distinction for slider √

### 0.1.7.26.24
- Implemented basic functionality, allowing users to manually enable and disable the overlay mode √
- Animation effects for enabling, disabling, and adjusting the overlay √
- Backend code organized √
- Frontend debounce processing to optimize the frequency of requests sent to the backend when changing opacity √
- When users focus on other windows, the focused window is brought to the front even if the overlay is enabled, improving user experience √
- The backend can detect if the currently focused window is on the primary screen and update whether the overlay window is at the forefront √

### 0.1.7.25.24
- FrontEnd UIUX √  
- Frame √

### Development phases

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

### Planned features

- Configurable list of applications that trigger the dimming. √
- Option to set different opacities for other screens. √
- User-friendly GUI for easy configuration of settings. √
- Hot-Key to turn on and turn off the feature. √
- Animation during the status change. √

## 中文

### 1.4.4（12.28.26）
- 新的安装向导：可以选择安装位置、开始菜单和桌面快捷方式，以及是否开机启动 √
- 新的程序图标，在深色和浅色背景上都清楚 √

### 1.4.3（12.28.26）
- 镜像的低档模糊清晰很多：0% 能看清倒影，滑块每一格都有变化 √
- 镜像和剧场全程由显卡绘制：画面更清晰，CPU 占用却比 1.4.2 更低 √
- 每个程序可以分别设置全屏时和窗口使用时的模式；原有设置自动转换 √
- 托盘图标更清晰，并跟随任务栏的深浅 √

### 1.4.2（12.27.26）
- 镜像 / 剧场模式下，旋钮调整光效亮度；触摸条改用无衬线字体 √

### 1.4.1（12.27.26）
- 镜像 / 剧场模式下，没有光效的副屏变成纯黑 √

### 1.4.0（12.27.26）
- Stream Deck 插件：旋钮调整遮罩深浅，按钮开关遮罩 / 镜像 / 剧场 √
- 启动参数 `--hidden`：只启动到托盘 √

### 1.3.0（12.27.26）
- 镜像模式可调整模糊强度 √
- 开启更顺滑：遮罩窗口提前备好，光效从暗处渐渐亮起 √

### 1.2.0（12.27.26）
- 每个程序可指定模式，全屏或窗口状态都能触发 √
- 全新界面，支持中文和英文 √
- 主屏右上角通知 √
- 降低资源占用：托盘待机内存减少约三分之二，画面静止时光效不再重绘 √
- 打包后自动清理旧版本 √

### 1.1.0（12.27.26）
- 触发调暗的应用程序列表：任意全屏应用 / 仅列表内 / 排除列表内，可设为“获得焦点即触发” √
- 每块副屏可单独停用或设置不透明度 √
- 图形化设置页面，所有设置自动保存 √
- 全局快捷键，可在设置中修改 √
- 状态变化动画改为按时间平滑过渡，时长可调 √
- 镜像模式与剧场模式完成 √
- 修复混合缩放多屏下遮罩尺寸错误、退出后遮罩残留、自动模式漏判等问题 √

### 0.1.7.31.24
- 加入了镜像模式的前端组件 √
- UI优化：按钮重新设计，前端更新 √

### 0.1.7.27.24
- 实现了自动检测全屏的功能 √
- 全屏状态下自动启动黑屏模式 √
- 退出全屏或者聚焦的软件不是全屏的时候会退出黑屏模式 √
- 手动关闭或者开启黑屏模式会关闭自动模式防止逻辑冲突 √
- UI优化：按钮更新，滑动块不同颜色的区分 √

### 0.1.7.26.24
- 实现了基础功能，用户可以手动开启和关闭遮罩模式 √
- 开启和关闭以及调整遮罩时的动画效果 √
- 后端代码规整 √
- 前端防抖处理，优化更改不透明度时向后端发送的请求频率 √
- 用户聚焦于其他窗口时，哪怕开启了遮罩也会将用户聚焦的窗体向上调，优化用户使用体验 √
- 后端可以检测当前聚焦的窗口是否位于主屏幕而更新遮罩的窗体是否位于最前端 √

### 0.1.7.25.24
- 前端 UIUX √  
- 基础框架创建 √

### 开发阶段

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

### 计划功能

- 可配置的触发调暗的应用程序列表。 √
- 为其他屏幕设置不同的透明度选项。 √
- 用户友好的 GUI，便于配置设置。 √
- 开启和关闭功能的快捷键。 √
- 状态变化时的动画效果。 √
