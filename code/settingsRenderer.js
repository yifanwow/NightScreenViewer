const $ = (id) => document.getElementById(id);

const HOTKEY_LABELS = {
  toggle: 'Dimming on / off',
  auto: 'Auto mode on / off',
  opacityUp: 'Darker',
  opacityDown: 'Lighter'
};

let state;
let recording = null; // 正在录制的快捷键名称
const rendered = {};

// 窗口标题等内容来自其他程序，一律通过属性写入，不拼接 HTML
function element(tag, props = {}, ...children) {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children);
  return node;
}

// 只在数据变化时重建对应区域，避免打断正在进行的拖动
function renderWhenChanged(key, data, render) {
  const json = JSON.stringify(data);
  if (rendered[key] === json) return;
  rendered[key] = json;
  render();
}

function updateSetting(key, value) {
  state.settings = { ...state.settings, [key]: value };
  window.nsv.updateSettings({ [key]: value });
}

// ---- 屏幕 ----

function renderDisplays() {
  $('displays').replaceChildren(
    ...state.displays
      .filter((display) => !display.primary)
      .map((display) => {
        const saved = state.settings.displays[display.id] ?? { enabled: true, opacity: null };
        const enabled = element('input', { type: 'checkbox', checked: saved.enabled });
        const custom = element('input', { type: 'checkbox', checked: saved.opacity !== null });
        const slider = element('input', {
          type: 'range',
          min: 0,
          max: 100,
          value: saved.opacity ?? state.settings.opacity,
          ariaLabel: `Opacity of ${display.name}`
        });
        const value = element('output');

        const refresh = () => {
          custom.disabled = !enabled.checked;
          slider.disabled = !enabled.checked || !custom.checked;
          if (!custom.checked) slider.value = state.settings.opacity;
          value.textContent = `${slider.value}%`;
          paintSlider(slider);
        };
        const commit = () => {
          refresh();
          const displays = {
            ...state.settings.displays,
            [display.id]: {
              enabled: enabled.checked,
              opacity: custom.checked ? Number(slider.value) : null
            }
          };
          updateSetting('displays', displays);
          rendered.displays = JSON.stringify(displaysData());
        };
        for (const input of [enabled, custom, slider]) input.addEventListener('input', commit);
        refresh();

        const size = `${display.width}×${display.height}`;
        return element(
          'div',
          { className: 'display' },
          element(
            'label',
            { className: 'check-label' },
            enabled,
            element('span', { className: 'name', textContent: display.name }),
            element('small', { textContent: size })
          ),
          element(
            'div',
            { className: 'row' },
            element('label', { className: 'check-label' }, custom, 'Own opacity'),
            slider,
            value
          )
        );
      })
  );
  if (!$('displays').children.length) {
    $('displays').append(element('p', { className: 'hint', textContent: 'No secondary screen connected.' }));
  }
}

const displaysData = () => [state.displays, state.settings.displays, state.settings.opacity];

// ---- 应用列表 ----

function setApps(apps) {
  updateSetting('apps', apps);
  render(state);
}

function addApp(exe) {
  if (exe && !state.settings.apps.some((app) => app.exe === exe)) {
    setApps([...state.settings.apps, { exe, trigger: 'fullscreen' }]);
  }
}

function renderApps() {
  const { apps, ruleMode } = state.settings;
  $('ruleMode').value = ruleMode;
  $('appRules').hidden = ruleMode === 'all';

  $('apps').replaceChildren(
    ...apps.map((app) => {
      const row = element('li', { className: 'row' }, element('span', { className: 'name', textContent: app.exe }));
      if (ruleMode === 'include') {
        const trigger = element(
          'select',
          { ariaLabel: `When to dim for ${app.exe}` },
          element('option', { value: 'fullscreen', textContent: 'When full-screen' }),
          element('option', { value: 'focus', textContent: 'Whenever focused' })
        );
        trigger.value = app.trigger;
        trigger.addEventListener('change', () =>
          setApps(apps.map((a) => (a.exe === app.exe ? { ...a, trigger: trigger.value } : a)))
        );
        row.append(trigger);
      }
      const remove = element('button', { className: 'button small', textContent: 'Remove' });
      remove.addEventListener('click', () => setApps(apps.filter((a) => a.exe !== app.exe)));
      row.append(remove);
      return row;
    })
  );
  if (!apps.length) {
    $('apps').append(element('li', { className: 'hint', textContent: 'No apps added yet.' }));
  }

  const available = state.apps.filter((running) => !apps.some((app) => app.exe === running.exe));
  $('runningApps').replaceChildren(
    element('option', { value: '', textContent: 'Add a running app…' }),
    ...available.map(({ exe, title }) =>
      element('option', { value: exe, textContent: `${exe} (${title.slice(0, 40)})` })
    )
  );
}

$('ruleMode').addEventListener('change', (event) => {
  updateSetting('ruleMode', event.target.value);
  render(state);
});
$('runningApps').addEventListener('mousedown', () => window.nsv.listApps());
$('runningApps').addEventListener('change', (event) => addApp(event.target.value));
$('browse').addEventListener('click', async () => addApp(await window.nsv.browseApp()));

// ---- 快捷键 ----

function renderHotkeys() {
  $('hotkeys').replaceChildren(
    ...Object.entries(HOTKEY_LABELS).map(([name, label]) => {
      const accelerator = state.settings.hotkeys[name];
      const failed = state.hotkeyErrors.includes(name);
      const button = element('button', {
        className: `hotkey${recording === name ? ' recording' : ''}${failed ? ' error' : ''}`,
        textContent: recording === name ? 'Press keys…' : accelerator || 'Off'
      });
      button.addEventListener('click', () => startRecording(name));
      const row = element('div', { className: 'row' }, element('span', { className: 'name', textContent: label }));
      if (failed && recording !== name) {
        row.append(element('small', { className: 'error', textContent: 'In use by another app' }));
      }
      row.append(button);
      return row;
    })
  );
}

function startRecording(name) {
  recording = name;
  window.nsv.suspendHotkeys(); // 否则已注册的组合键不会传到这个页面
  render(state);
}

function stopRecording(accelerator) {
  const name = recording;
  recording = null;
  if (accelerator === undefined) {
    window.nsv.resumeHotkeys();
  } else {
    const hotkeys = { ...state.settings.hotkeys };
    // 同一组合只能对应一个功能，后设置的生效
    for (const other of Object.keys(hotkeys)) {
      if (accelerator && hotkeys[other] === accelerator) hotkeys[other] = '';
    }
    updateSetting('hotkeys', { ...hotkeys, [name]: accelerator });
  }
  render(state);
}

window.addEventListener('keydown', (event) => {
  if (!recording) return;
  event.preventDefault();
  if (event.code === 'Escape') return stopRecording();
  if (event.code === 'Backspace') return stopRecording('');
  const accelerator = toAccelerator(event);
  if (accelerator) stopRecording(accelerator);
});
window.addEventListener('blur', () => recording && stopRecording());

// ---- 外观 ----

const formats = {
  fadeMs: (value) => (value === 0 ? 'Off' : `${(value / 1000).toFixed(1)} s`),
  ambientBrightness: (value) => `${value}%`
};

function showRange(key) {
  $(`${key}Value`).textContent = formats[key](Number($(key).value));
  paintSlider($(key));
}

for (const key of Object.keys(formats)) {
  $(key).addEventListener('input', () => {
    showRange(key);
    updateSetting(key, Number($(key).value));
  });
}

// ----

function render(next) {
  state = next;
  const { settings } = state;
  renderWhenChanged('displays', displaysData(), renderDisplays);
  renderWhenChanged('apps', [settings.apps, settings.ruleMode, state.apps], renderApps);
  renderWhenChanged('hotkeys', [settings.hotkeys, state.hotkeyErrors, recording], renderHotkeys);
  for (const key of Object.keys(formats)) {
    if (document.activeElement !== $(key)) $(key).value = settings[key];
    showRange(key);
  }
}

$('backButton').addEventListener('click', () => window.nsv.goBack());
window.nsv.onState(render);
window.nsv.getState().then(render);
window.nsv.listApps();
