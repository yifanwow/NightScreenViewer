const { app, BrowserWindow, dialog, ipcMain, shell } = require('electron');
const path = require('path');
const { Backend } = require('./backend');
const { createMenu } = require('./menu');
const { createTray } = require('./tray');
const { registerHotkeys, suspendHotkeys } = require('./hotkeys');
const { load, save, normalize, normalizeExe } = require('./settings');

const OPACITY_STEP = 5;
const SAVE_DELAY_MS = 300;

let mainWindow;
let tray;
let quitting = false;
let saveTimer = null;
let settingsFile;
let settings;

// 不需要保存的运行状态
const runtime = {
  manual: false,
  active: false,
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

const getState = () => ({ settings, ...runtime });

function publish() {
  if (mainWindow && !mainWindow.isDestroyed()) mainWindow.webContents.send('state', getState());
  tray?.update(getState());
}

function sendConfig() {
  const { hotkeys, ...config } = settings;
  backend.send({ type: 'config', config: { ...config, manual: runtime.manual } });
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

const actions = {
  toggle: () => setDimming(!runtime.active),
  auto: () => updateSettings({ auto: !settings.auto }),
  opacityUp: () => updateSettings({ opacity: settings.opacity + OPACITY_STEP }),
  opacityDown: () => updateSettings({ opacity: settings.opacity - OPACITY_STEP })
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
    case 'state':
      runtime.active = message.active;
      runtime.app = message.app ?? null;
      break;
    case 'displays':
      runtime.displays = message.displays;
      break;
    case 'apps':
      runtime.apps = message.apps;
      break;
    case 'error':
      console.error('Backend:', message.message);
      runtime.error = message.message;
      break;
  }
  publish();
});

backend.on('exited', (reason) => {
  console.error('Backend stopped:', reason);
  runtime.active = false;
  runtime.error = `Backend stopped (${reason})`;
  publish();
});

function showWindow() {
  if (mainWindow.isMinimized()) mainWindow.restore();
  mainWindow.show();
  mainWindow.focus();
}

function createWindow() {
  mainWindow = new BrowserWindow({
    width: 770,
    height: 540,
    minWidth: 420,
    minHeight: 420,
    backgroundColor: '#1e272e',
    icon: path.join(__dirname, 'IMG/logo/logo.png'),
    webPreferences: {
      preload: path.join(__dirname, 'preload.js')
    }
  });

  mainWindow.loadFile('index.html');
  mainWindow.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));

  // 关闭窗口时最小化到托盘
  mainWindow.on('close', (event) => {
    if (!quitting) {
      event.preventDefault();
      mainWindow.hide();
    }
  });
  // 录制快捷键时离开页面，确保快捷键恢复
  mainWindow.on('blur', () => {
    applyHotkeys();
    publish();
  });

  createMenu({
    openPage: (page) => mainWindow.loadFile(page),
    openExternal: (url) => shell.openExternal(url),
    quit: () => app.quit()
  });
  tray = createTray({
    show: showWindow,
    toggleWindow: () => (mainWindow.isVisible() ? mainWindow.hide() : showWindow()),
    setDimming,
    setAuto: (auto) => updateSettings({ auto }),
    quit: () => app.quit()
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
ipcMain.on('go-back', () => mainWindow.loadFile('index.html'));
ipcMain.handle('browse-app', async () => {
  const { filePaths } = await dialog.showOpenDialog(mainWindow, {
    title: 'Choose an application',
    properties: ['openFile'],
    filters: [{ name: 'Applications', extensions: ['exe'] }]
  });
  return normalizeExe(filePaths[0]);
});

if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on('second-instance', showWindow);
  app.on('before-quit', () => {
    quitting = true;
  });
  app.on('will-quit', () => {
    saveNow();
    suspendHotkeys();
    backend.stop();
  });
  app.whenReady().then(() => {
    settingsFile = path.join(app.getPath('userData'), 'settings.json');
    settings = load(settingsFile);
    createWindow();
    applyHotkeys();
    backend.start();
    publish();
  });
}
