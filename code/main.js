const { app, BrowserWindow, Menu, dialog, ipcMain, shell } = require('electron');
const fs = require('fs');
const path = require('path');
const { Backend } = require('./backend');
const { createTray } = require('./tray');
const { registerHotkeys, suspendHotkeys } = require('./hotkeys');
const { RemoteServer, Dial } = require('./remote');
const { load, save, normalize, normalizeExe } = require('./settings');
const { resolveLanguage, translate } = require('./i18n');

const OPACITY_STEP = 5;
const SAVE_DELAY_MS = 300;
const DEFAULT_OPACITY = 50;
const HIDDEN_ARG = '--hidden'; // 只启动到托盘，不打开窗口
const LINKS = {
  github: 'https://github.com/yifanwow/NightScreenViewer',
  website: 'https://yifanovo.com'
};

// 界面很简单，不需要显卡加速，可以省掉一个占用上百 MB 的 GPU 进程
app.disableHardwareAcceleration();

let mainWindow = null; // 关闭到托盘后为 null
let tray;
let saveTimer = null;
let settingsFile;
let settings;

// 不需要保存的运行状态
const runtime = {
  manual: false,
  active: false,
  effect: 'none', // 当前实际显示的效果，自动模式下可能与设置不同
  app: null,
  displays: [],
  apps: [],
  hotkeyErrors: [],
  error: null
};

const backend = new Backend(
  app.isPackaged
    ? path.join(process.resourcesPath, 'backend', 'NightScreenViewerBackend.exe')
    : path.join(
        __dirname,
        '../backend/NightScreenViewerBackend/bin/Release/net8.0-windows/NightScreenViewerBackend.exe'
      )
);

const getLanguage = () => resolveLanguage(settings.language, app.getLocale());
const t = (key, values) => translate(getLanguage(), key, values);
const getState = () => ({ settings, ...runtime, language: getLanguage(), version: app.getVersion() });

function publish() {
  mainWindow?.webContents.send('state', getState());
  tray?.update(getState(), t);
  remote.publish({
    mode: currentMode(),
    opacity: settings.opacity,
    brightness: settings.ambientBrightness,
    auto: settings.auto
  });
}

function sendConfig() {
  const { hotkeys, language, notifications, ...config } = settings;
  backend.send({ type: 'config', config: { ...config, manual: runtime.manual } });
}

function notify(title, body = '', icon = 'off') {
  if (settings.notifications) backend.send({ type: 'notify', title, body, icon });
}

const modeOf = (effect) => (effect === 'none' ? 'dim' : effect);

function notifyDimming(on, effect, body) {
  if (on) notify(t(modeOf(effect)), body, modeOf(effect));
  else notify(t('noticeOff'), body);
}

function saveNow() {
  if (!saveTimer) return;
  clearTimeout(saveTimer);
  saveTimer = null;
  save(settingsFile, settings);
}

function updateSettings(patch) {
  settings = normalize({ ...settings, ...patch });
  if (patch.hotkeys) applyHotkeys();

  // 直接选择镜像 / 剧场效果时立即展示，不需要再点一次开关
  if (patch.effect && patch.effect !== 'none' && !settings.auto) runtime.manual = true;
  if (settings.auto) runtime.manual = false;

  clearTimeout(saveTimer);
  saveTimer = setTimeout(saveNow, SAVE_DELAY_MS);
  sendConfig();
  publish();
}

// 手动开关会关闭自动模式，避免两者互相冲突
function setDimming(on) {
  runtime.manual = on;
  updateSettings({ auto: false });
}

// 来自快捷键和托盘的操作看不到界面，用通知反馈结果
function setDimmingWithNotice(on) {
  setDimming(on);
  notifyDimming(on, settings.effect);
}

function setAutoWithNotice(auto) {
  notify(t(auto ? 'noticeAutoOn' : 'noticeAutoOff'));
  updateSettings({ auto });
}

function stepOpacity(step) {
  updateSettings({ opacity: settings.opacity + step });
  notify(t('noticeOpacity', { value: settings.opacity }), '', 'dim');
}

// 手动模式直接看设定而不等后端确认，连续操作时才不会用到旧状态
function currentMode() {
  if (settings.auto) return runtime.active ? modeOf(runtime.effect) : null;
  return runtime.manual ? modeOf(settings.effect) : null;
}

// mode 为 null 表示关闭
function setMode(mode, opacity = settings.opacity) {
  runtime.manual = mode !== null;
  const patch = { auto: false, opacity };
  // 关闭时不能带 effect：updateSettings 会把选择镜像 / 剧场当成要打开
  if (mode !== null) patch.effect = mode === 'dim' ? 'none' : mode;
  updateSettings(patch);
}

// Stream Deck 的操作。设备上能直接看到结果，所以不弹通知
const dial = new Dial();
const remote = new RemoteServer(({ type, mode, delta }) => {
  const current = currentMode();
  if (type === 'toggle') {
    dial.reset();
    // 上次的值是 0 时遮罩看不见，改用默认值
    setMode(current === mode ? null : mode, settings.opacity || DEFAULT_OPACITY);
    return;
  }
  // 镜像 / 剧场开着时调整光效亮度，不切换模式，也不影响自动模式
  if (current === 'mirror' || current === 'theater') {
    updateSettings({ ambientBrightness: settings.ambientBrightness + delta });
    return;
  }
  const on = current === 'dim';
  const next = dial.turn(on, settings.opacity, delta);
  if (on && next.on) updateSettings({ opacity: next.opacity });
  else if (on || next.on) setMode(next.on ? 'dim' : null, next.opacity);
});

// 告诉插件本程序装在哪里，它可以在没运行时启动；写入动作本身也通知它可以连接了
function announce() {
  if (!app.isPackaged) return;
  try {
    fs.writeFileSync(path.join(app.getPath('userData'), 'control.json'), JSON.stringify({ exe: process.execPath }));
  } catch (error) {
    console.error('Could not write control.json:', error.message);
  }
}

const actions = {
  toggle: () => setDimmingWithNotice(!runtime.active),
  auto: () => setAutoWithNotice(!settings.auto),
  opacityUp: () => stepOpacity(OPACITY_STEP),
  opacityDown: () => stepOpacity(-OPACITY_STEP)
};

function applyHotkeys() {
  runtime.hotkeyErrors = registerHotkeys(settings.hotkeys, actions);
}

backend.on('started', () => {
  runtime.error = null;
  sendConfig();
  publish();
});

backend.on('message', (message) => {
  switch (message.type) {
    case 'state': {
      const changed =
        message.active !== runtime.active || (message.active && message.effect !== runtime.effect);
      const appName = (message.app ?? runtime.app ?? '').replace(/\.exe$/, '');
      runtime.active = message.active;
      runtime.effect = message.effect;
      runtime.app = message.app ?? null;
      if (changed && settings.auto) notifyDimming(message.active, message.effect, appName);
      break;
    }
    case 'displays':
      runtime.displays = message.displays;
      break;
    case 'apps':
      runtime.apps = message.apps;
      break;
    case 'error':
      console.error('Backend:', message.message);
      runtime.error = message.code === 'capture' ? 'errorCapture' : 'errorOther';
      break;
  }
  publish();
});

backend.on('exited', (reason) => {
  console.error('Backend stopped:', reason);
  runtime.active = false;
  runtime.error = 'errorBackend';
  publish();
});

function showWindow() {
  if (!mainWindow) return createWindow();
  if (mainWindow.isMinimized()) mainWindow.restore();
  mainWindow.show();
  mainWindow.focus();
}

function createWindow() {
  const window = new BrowserWindow({
    width: 900,
    height: 620,
    minWidth: 760,
    minHeight: 540,
    show: false,
    backgroundColor: '#100d18',
    icon: path.join(__dirname, 'IMG/logo/logo.png'),
    titleBarStyle: 'hidden',
    titleBarOverlay: { color: '#00000000', symbolColor: '#b9b0c9', height: 40 },
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      spellcheck: false
    }
  });
  mainWindow = window;

  window.once('ready-to-show', () => window.show());
  window.loadFile('index.html');
  window.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));

  // 录制快捷键时切走或关闭窗口，确保快捷键恢复
  window.on('blur', () => {
    applyHotkeys();
    publish();
  });
  // 关闭即销毁，只留托盘，页面占用的内存全部释放
  window.on('closed', () => {
    mainWindow = null;
    applyHotkeys();
  });
}

ipcMain.handle('get-state', getState);
ipcMain.on('update-settings', (_event, patch) => updateSettings(patch));
ipcMain.on('set-dimming', (_event, on) => setDimming(on === true));
ipcMain.on('list-apps', () => backend.send({ type: 'listApps' }));
ipcMain.on('suspend-hotkeys', suspendHotkeys);
ipcMain.on('resume-hotkeys', () => {
  applyHotkeys();
  publish();
});
ipcMain.on('open-link', (_event, name) => {
  if (Object.hasOwn(LINKS, name)) shell.openExternal(LINKS[name]);
});
ipcMain.handle('browse-app', async () => {
  const { filePaths } = await dialog.showOpenDialog(mainWindow, {
    title: t('chooseApp'),
    properties: ['openFile'],
    filters: [{ name: t('applications'), extensions: ['exe'] }]
  });
  return normalizeExe(filePaths[0]);
});

if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on('second-instance', (_event, argv) => {
    if (!argv.includes(HIDDEN_ARG)) showWindow();
  });
  app.on('window-all-closed', () => {}); // 没有窗口时继续留在托盘
  app.on('will-quit', () => {
    saveNow();
    suspendHotkeys();
    remote.stop();
    backend.stop();
  });
  app.whenReady().then(() => {
    settingsFile = path.join(app.getPath('userData'), 'settings.json');
    settings = load(settingsFile);
    Menu.setApplicationMenu(null);
    tray = createTray({
      show: showWindow,
      toggleWindow: () => (mainWindow?.isVisible() ? mainWindow.close() : showWindow()),
      setDimming: setDimmingWithNotice,
      setAuto: setAutoWithNotice,
      quit: () => app.quit()
    });
    if (!process.argv.includes(HIDDEN_ARG)) createWindow();
    applyHotkeys();
    backend.start();
    publish();
    remote.start(announce);
  });
}
