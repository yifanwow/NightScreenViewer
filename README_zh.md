<div align="center">

<img src="img/nsv_logo.png" alt="NightScreenViewer 标志" width="100%">

# NightScreenViewer

**主屏专注当下，副屏退到暗处，或随画面一起发光。**

### [下载](https://github.com/yifanwow/NightScreenViewer/releases/latest)

[官网与在线体验](https://nsv.yifanovo.com) · [English](README.md) · [更新记录](CHANGELOG.md)

Windows 10 / 11 · 中文与 English

</div>

NightScreenViewer（NSV）为多屏桌面而做。在主屏玩游戏、看电影或专心工作时，它把其他屏幕调暗，或者让画面的光延伸过去；离开后，一切恢复原样。

<a href="https://nsv.yifanovo.com"><img src="docs/images/hero-zh.webp" alt="NightScreenViewer：光随影动，专注如一" width="100%"></a>

## 三种模式

<a href="https://nsv.yifanovo.com"><img src="docs/images/demo.webp" alt="从关闭依次切换到变暗、剧场和镜像" width="100%"></a>

### 变暗

窗口都在原处，只是暗下来。变暗程度可以统一调，也可以每块屏单独调。

<img src="docs/images/mode-dim.webp" alt="变暗模式：两侧屏幕变暗" width="100%">

### 镜像

主屏画面的模糊倒影，离主屏越远越暗。亮度和模糊强度都可以调。

<img src="docs/images/mode-mirror.webp" alt="镜像模式：游戏画面的模糊倒影映在两侧屏幕" width="100%">

### 剧场

只取画面边缘的颜色向两侧晕开，像光落在墙上。

<img src="docs/images/mode-theater.webp" alt="剧场模式：画面边缘的颜色在两侧屏幕晕开" width="100%">

镜像和剧场点亮主屏左右相邻的屏幕，更远的屏幕变成纯黑，停用的屏幕保持原样。

## 自动触发

每个程序都可以有自己的模式，全屏时和窗口使用时分别设置。离开程序，桌面随即恢复。

<img src="docs/images/app-auto-zh.webp" alt="自动页：每个程序分别设置全屏和窗口使用时的模式" width="100%">

## 软件界面

| 主页 | 屏幕 |
|:---:|:---:|
| <img src="docs/images/app-home-zh.webp" alt="主页：三种模式"> | <img src="docs/images/app-screens-zh.webp" alt="屏幕页：每块屏单独设置"> |
| **设置** | **英文界面** |
| <img src="docs/images/app-settings-zh.webp" alt="设置页：语言、通知和快捷键"> | <img src="docs/images/app-home-en.webp" alt="英文主页"> |

- **不打扰操作**：遮罩可以直接点穿，不抢焦点。点一下副屏上的窗口，它就会浮到遮罩上面。
- **记住你的设置**：所有参数自动保存。手动调暗每次启动时都是关闭的，不会一打开就黑屏。
- **安静待在托盘**：关闭窗口就释放界面占用的内存，画面静止时光效停止重绘。
- **变化有提示**：模式切换时在主屏右上角短暂提示，可以关闭。

## 快捷键

| 按键 | 作用 |
|---|---|
| `Ctrl` `Alt` `D` | 开启 / 关闭调暗 |
| `Ctrl` `Alt` `N` | 开启 / 关闭自动模式 |
| `Ctrl` `Alt` `PageUp` / `PageDown` | 更暗 / 更亮 |

都可以在设置里修改或停用。

## Stream Deck

<img src="docs/images/stream-deck.webp" alt="变暗、镜像、剧场三个按键图标，镜像为开启状态" width="100%">

三种模式各有一个按键；另有一个合并按键，短按开关剧场，长按开关镜像。在 Stream Deck + 上，旋钮调整变暗程度，镜像和剧场时调整光效亮度，按下则开关调暗。NSV 没有运行时，会自动在托盘启动。

先运行一次 NSV，再从[发布页](https://github.com/yifanwow/NightScreenViewer/releases/latest)下载 `.streamDeckPlugin` 文件，双击安装。

## 安装

从[发布页](https://github.com/yifanwow/NightScreenViewer/releases/latest)下载并运行 `NightScreenViewer-Setup`。安装包还没有代码签名，Windows 可能会弹出 SmartScreen 提示。

关闭窗口后 NSV 会留在托盘，从托盘菜单选“退出”才会结束。

## 从源码构建

需要 [Node.js](https://nodejs.org) 22+ 和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```bash
git clone https://github.com/yifanwow/NightScreenViewer.git
cd NightScreenViewer/code
npm install
npm start          # 编译并运行
npm run dist       # 生成安装包到 code/dist/<版本号>
```

<details>
<summary>开发者信息</summary>

- `code/`：Electron 界面
- `backend/`：C# 后端，负责遮罩、抓屏和程序检测，通过 stdin / stdout 与界面通信，每行一条 JSON
- `streamdeck/`：Stream Deck 插件，用 `build.ps1` 生成
- 设置文件：`%APPDATA%\nightscreenviewer\settings.json`
- 测试：在仓库根目录运行 `dotnet test`，在 `code` 目录运行 `npm test`

</details>

## 反馈

遇到问题或有想法，欢迎[提交 Issue](https://github.com/yifanwow/NightScreenViewer/issues)。

<div align="center">

由 [Yifan Yu](https://yifanovo.com) 制作

</div>
