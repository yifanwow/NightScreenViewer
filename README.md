<div align="center">

<img src="img/nsv_logo.png" alt="NightScreenViewer logo" width="100%">

# NightScreenViewer

**Your main screen in focus. The others step back, or glow along with it.**

[Website & live demo](https://nsv.yifanovo.com) · [中文](README_zh.md) · [Changelog](CHANGELOG.md)

Windows 10 / 11 · English & 中文

</div>

NightScreenViewer (NSV) is for desks with more than one monitor. When you start a game, a film or focused work on the main screen, it dims the other screens or fills them with light from the picture, and brings everything back afterwards.

<a href="https://nsv.yifanovo.com"><img src="docs/images/hero-en.webp" alt="NightScreenViewer: dim the sides, keep watching" width="100%"></a>

## Three modes

<a href="https://github.com/yifanwow/NightScreenViewer/blob/main/docs/demo.mp4"><img src="docs/images/demo.webp" alt="Switching from off to Dim, Theater and Mirror" width="100%"></a>

<sub>Click the animation for the 60 fps video.</sub>

### Dim

Everything stays where it is, just darker. You choose how dark, for all screens or for each one.

<img src="docs/images/mode-dim.webp" alt="Dim mode: the side screens are darkened" width="100%">

### Mirror

A blurred reflection of the main screen that fades to black with distance. Brightness and blur are adjustable.

<img src="docs/images/mode-mirror.webp" alt="Mirror mode: a blurred reflection of the game on both side screens" width="100%">

### Theater

Only the colors at the edges of the picture spill over, like light on a wall.

<img src="docs/images/mode-theater.webp" alt="Theater mode: edge colors spread across both side screens" width="100%">

Mirror and Theater light up the screens directly left and right of the main one. Any further screens turn fully black, and screens you exclude are left alone.

## Starts by itself

Give each app its own mode, and choose whether it starts in full screen or as soon as the app is in use. Leave the app and your desktop returns.

<img src="docs/images/app-auto-en.webp" alt="Auto page: each app has its own trigger and mode" width="100%">

## A look inside

| Home | Screens |
|:---:|:---:|
| <img src="docs/images/app-home-en.webp" alt="Home page with the three modes"> | <img src="docs/images/app-screens-en.webp" alt="Screens page with per-screen dimming"> |
| **Settings** | **In Chinese** |
| <img src="docs/images/app-settings-en.webp" alt="Settings page with language, notifications and hotkeys"> | <img src="docs/images/app-home-zh.webp" alt="Home page in Chinese"> |

- **Stays out of the way**: overlays are click-through and never take focus. Click a window on a side screen and it comes out from under the dimming.
- **Remembers your setup**: every setting is saved. Manual dimming always starts off, so your screens never open black.
- **Light in the tray**: closing the window frees its memory, and glow effects stop redrawing while the picture is still.
- **Tells you what changed**: a short notification at the top right of the main screen, which you can turn off.

## Hotkeys

| Keys | Action |
|---|---|
| `Ctrl` `Alt` `D` | Dimming on / off |
| `Ctrl` `Alt` `N` | Auto mode on / off |
| `Ctrl` `Alt` `PageUp` / `PageDown` | Darker / lighter |

All of them can be changed or disabled in the settings.

## Stream Deck

<img src="docs/images/stream-deck.webp" alt="Stream Deck key icons for Dim, Mirror and Theater, with Mirror on" width="100%">

One key per mode. On Stream Deck +, the dial sets the dimming level, or the glow brightness in Mirror and Theater, and a press turns dimming on or off. If NSV is not running, it starts in the tray.

Build the plugin with `streamdeck/build.ps1`, then double-click the `.streamDeckPlugin` file in `streamdeck/dist`. Run the packaged NSV app once first, so the plugin can find it.

## Build from source

There is no download yet. You need [Node.js](https://nodejs.org) 22+ and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone https://github.com/yifanwow/NightScreenViewer.git
cd NightScreenViewer/code
npm install
npm start          # build and run
npm run dist       # create an installer in code/dist/<version>
```

Closing the window keeps NSV in the tray. To exit, use **Quit** in the tray menu.

<details>
<summary>For developers</summary>

- `code/`: Electron interface
- `backend/`: C# engine for overlays, screen capture and app detection. It talks to the interface over stdin / stdout, one JSON message per line
- `streamdeck/`: Stream Deck plugin
- Settings: `%APPDATA%\nightscreenviewer\settings.json`
- Tests: `dotnet test` in the repository root, `npm test` in `code`

</details>

## Feedback

Found a problem or have an idea? [Open an issue](https://github.com/yifanwow/NightScreenViewer/issues).

<div align="center">

Made by [Yifan Yu](https://yifanovo.com)

</div>
