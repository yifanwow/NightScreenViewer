const test = require('node:test');
const assert = require('node:assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { normalize, normalizeExe, load, save } = require('../settings');
const { toAccelerator } = require('../accelerator');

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
    apps: [{ exe: 'C:\\Games\\Game.EXE' }, { exe: 'game' }, { exe: 'vlc.exe', trigger: 'focus' }, null, {}],
    displays: { a: { enabled: false, opacity: null }, b: { opacity: -5 }, c: 'x' },
    hotkeys: { toggle: '', auto: 5 }
  });
  assert.equal(result.opacity, 100);
  assert.equal(result.fadeMs, 600);
  assert.equal(result.effect, 'none');
  assert.deepEqual(result.apps, [
    { exe: 'game.exe', trigger: 'fullscreen' },
    { exe: 'vlc.exe', trigger: 'focus' }
  ]);
  assert.deepEqual(result.displays, { a: { enabled: false, opacity: null }, b: { enabled: true, opacity: 0 } });
  assert.equal(result.hotkeys.toggle, '');
  assert.equal(result.hotkeys.auto, 'Ctrl+Alt+N');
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
