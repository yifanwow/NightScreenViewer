// 设置的读取、校验和保存。校验集中在这里，其余代码可以放心使用结果。
const fs = require('fs');

const EFFECTS = ['none', 'mirror', 'theater'];
const LANGUAGES = ['system', 'zh', 'en'];
const APP_MODES = ['dim', 'mirror', 'theater', 'off'];

const DEFAULT_HOTKEYS = {
  toggle: 'Ctrl+Alt+D',
  auto: 'Ctrl+Alt+N',
  opacityUp: 'Ctrl+Alt+PageUp',
  opacityDown: 'Ctrl+Alt+PageDown'
};

const isObject = (value) => typeof value === 'object' && value !== null && !Array.isArray(value);
const oneOf = (value, allowed) => (allowed.includes(value) ? value : allowed[0]);

function integer(value, min, max, fallback) {
  const number = Math.round(value);
  return typeof value === 'number' && Number.isFinite(number)
    ? Math.min(max, Math.max(min, number))
    : fallback;
}

// 接受完整路径或名称，统一成小写的 xxx.exe；无效时返回 null
function normalizeExe(value) {
  if (typeof value !== 'string') return null;
  const name = value.trim().replace(/^"|"$/g, '').split(/[\\/]/).pop().trim().toLowerCase();
  if (!name || /[<>:"|?*]/.test(name)) return null;
  return name.endsWith('.exe') ? name : `${name}.exe`;
}

// 1.4.2 及以前，每个程序只有一个模式，trigger 为 focus 时不全屏也触发
function migrateApp({ exe, trigger, mode, ...app }) {
  if (app.fullscreen !== undefined || app.windowed !== undefined) return { exe, ...app };
  return { exe, fullscreen: mode, windowed: trigger === 'focus' ? oneOf(mode, APP_MODES) : 'off' };
}

function normalizeApps(value) {
  const apps = new Map();
  for (const app of Array.isArray(value) ? value : []) {
    const exe = normalizeExe(app?.exe);
    if (exe && !apps.has(exe)) {
      const { fullscreen, windowed } = migrateApp(app);
      apps.set(exe, {
        exe,
        fullscreen: oneOf(fullscreen, APP_MODES),
        windowed: APP_MODES.includes(windowed) ? windowed : 'off'
      });
    }
  }
  return [...apps.values()];
}

function normalizeDisplays(value) {
  const displays = {};
  for (const [id, display] of Object.entries(isObject(value) ? value : {})) {
    if (!isObject(display)) continue;
    displays[id] = {
      enabled: display.enabled !== false,
      opacity: integer(display.opacity, 0, 100, null) // null = 跟随全局
    };
  }
  return displays;
}

function normalizeHotkeys(value) {
  const hotkeys = {};
  for (const [name, fallback] of Object.entries(DEFAULT_HOTKEYS)) {
    // 空字符串表示用户主动停用了这个快捷键
    hotkeys[name] = typeof value?.[name] === 'string' ? value[name] : fallback;
  }
  return hotkeys;
}

// 1.1 用一个全局的 ruleMode 解释程序列表，现在每个程序有自己的模式
function migrate({ ruleMode, ...raw }) {
  if (ruleMode === undefined) return raw;
  const mode = ruleMode === 'exclude' ? 'off' : raw.effect === 'none' ? 'dim' : raw.effect;
  const apps = ruleMode === 'all' || !Array.isArray(raw.apps) ? [] : raw.apps;
  return { ...raw, autoFullscreen: ruleMode !== 'include', apps: apps.map((app) => ({ ...app, mode })) };
}

function normalize(value) {
  const raw = migrate(isObject(value) ? value : {});
  return {
    auto: raw.auto === true,
    opacity: integer(raw.opacity, 0, 100, 50),
    effect: oneOf(raw.effect, EFFECTS),
    ambientBrightness: integer(raw.ambientBrightness, 10, 100, 60),
    mirrorBlur: integer(raw.mirrorBlur, 0, 100, 50),
    fadeMs: integer(raw.fadeMs, 0, 3000, 600),
    autoFullscreen: raw.autoFullscreen !== false,
    language: oneOf(raw.language, LANGUAGES),
    notifications: raw.notifications !== false,
    apps: normalizeApps(raw.apps),
    displays: normalizeDisplays(raw.displays),
    hotkeys: normalizeHotkeys(raw.hotkeys)
  };
}

function load(file) {
  try {
    return normalize(JSON.parse(fs.readFileSync(file, 'utf8')));
  } catch (error) {
    if (error.code !== 'ENOENT') console.error('Could not read settings, using defaults:', error.message);
    return normalize({});
  }
}

// 先写临时文件再替换，避免写到一半断电损坏设置
function save(file, settings) {
  try {
    fs.writeFileSync(`${file}.tmp`, JSON.stringify(settings, null, 2));
    fs.renameSync(`${file}.tmp`, file);
  } catch (error) {
    console.error('Could not save settings:', error.message);
  }
}

module.exports = { normalize, normalizeExe, load, save };
