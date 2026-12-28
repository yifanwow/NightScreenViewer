const test = require('node:test');
const assert = require('node:assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { normalize, normalizeExe, load, save } = require('../settings');
const { toAccelerator } = require('../accelerator');
const { STRINGS, translate, resolveLanguage } = require('../i18n');

test('normalize fills defaults and is idempotent', () => {
  const defaults = normalize(undefined);
  assert.equal(defaults.opacity, 50);
  assert.equal(defaults.effect, 'none');
  assert.equal(defaults.hotkeys.toggle, 'Ctrl+Alt+D');
  assert.deepEqual(normalize(defaults), defaults);
});

test('normalize clamps and rejects bad values', () => {
  const result = normalize({
    opacity: 250,
    fadeMs: 'fast',
    effect: 'disco',
    apps: [{ exe: 'C:\\Games\\Game.EXE' }, { exe: 'game' }, { exe: 'vlc.exe', fullscreen: 'theater', windowed: 'x' }, null, {}],
    displays: { a: { enabled: false, opacity: null }, b: { opacity: -5 }, c: 'x' },
    hotkeys: { toggle: '', auto: 5 }
  });
  assert.equal(result.opacity, 100);
  assert.equal(result.fadeMs, 600);
  assert.equal(result.effect, 'none');
  assert.deepEqual(result.apps, [
    { exe: 'game.exe', fullscreen: 'dim', windowed: 'off' },
    { exe: 'vlc.exe', fullscreen: 'theater', windowed: 'off' }
  ]);
  assert.deepEqual(result.displays, { a: { enabled: false, opacity: null }, b: { enabled: true, opacity: 0 } });
  assert.equal(result.hotkeys.toggle, '');
  assert.equal(result.hotkeys.auto, 'Ctrl+Alt+N');
});

test('settings from 1.1 are migrated', () => {
  const old = { effect: 'mirror', apps: [{ exe: 'a.exe', trigger: 'focus' }] };
  const include = normalize({ ...old, ruleMode: 'include' });
  assert.equal(include.autoFullscreen, false);
  assert.deepEqual(include.apps, [{ exe: 'a.exe', fullscreen: 'mirror', windowed: 'mirror' }]);
  const exclude = normalize({ ...old, ruleMode: 'exclude' });
  assert.equal(exclude.autoFullscreen, true);
  assert.deepEqual(exclude.apps, [{ exe: 'a.exe', fullscreen: 'off', windowed: 'off' }]);
  assert.deepEqual(normalize({ ...old, ruleMode: 'all' }).apps, []);
});

test('apps with a single mode (up to 1.4.2) keep behaving the same', () => {
  const { apps } = normalize({
    apps: [
      { exe: 'player.exe', trigger: 'fullscreen', mode: 'theater' },
      { exe: 'editor.exe', trigger: 'focus', mode: 'dim' },
      { exe: 'chat.exe', trigger: 'focus', mode: 'off' }
    ]
  });
  assert.deepEqual(apps, [
    { exe: 'player.exe', fullscreen: 'theater', windowed: 'off' },
    { exe: 'editor.exe', fullscreen: 'dim', windowed: 'dim' },
    { exe: 'chat.exe', fullscreen: 'off', windowed: 'off' }
  ]);
  assert.deepEqual(normalize({ apps }).apps, apps);
});

test('both languages define the same texts', () => {
  assert.deepEqual(Object.keys(STRINGS.zh).sort(), Object.keys(STRINGS.en).sort());
  assert.equal(translate('en', 'forApp', { app: 'vlc' }), 'Started by vlc');
  assert.equal(resolveLanguage('system', 'zh-CN'), 'zh');
  assert.equal(resolveLanguage('system', 'de'), 'en');
  assert.equal(resolveLanguage('en', 'zh-CN'), 'en');
});

test('normalizeExe rejects empty and invalid names', () => {
  assert.equal(normalizeExe(undefined), null);
  assert.equal(normalizeExe('  '), null);
  assert.equal(normalizeExe('a|b.exe'), null);
});

test('settings survive a save / load round trip and a corrupt file', () => {
  const file = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'nsv-')), 'settings.json');
  const settings = normalize({ opacity: 73, apps: [{ exe: 'a.exe' }] });
  save(file, settings);
  assert.deepEqual(load(file), settings);
  fs.writeFileSync(file, '{broken');
  assert.deepEqual(load(file), normalize({}));
});

test('toAccelerator needs a modifier except for function keys', () => {
  const key = (code, mods = {}) => toAccelerator({ code, ...mods });
  assert.equal(key('KeyD', { ctrlKey: true, altKey: true }), 'Ctrl+Alt+D');
  assert.equal(key('Digit1', { altKey: true, shiftKey: true }), 'Alt+Shift+1');
  assert.equal(key('ArrowUp', { ctrlKey: true }), 'Ctrl+Up');
  assert.equal(key('F9'), 'F9');
  assert.equal(key('KeyD'), null);
  assert.equal(key('KeyD', { shiftKey: true }), null);
  assert.equal(key('ControlLeft', { ctrlKey: true }), null);
});
