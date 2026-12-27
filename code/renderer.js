// 页面只负责展示状态和转发操作，真正的状态在主进程里
const $ = (id) => document.getElementById(id);

const HOTKEYS = {
  toggle: 'hotkeyToggle',
  auto: 'hotkeyAuto',
  opacityUp: 'hotkeyUp',
  opacityDown: 'hotkeyDown'
};
const MAP_HEIGHT = 170;
const STATUS = { none: 'dimmed', mirror: 'mirrorOn', theater: 'theaterOn' };

let state;
let recording = null; // 正在录制的快捷键名称
const rendered = {};

const t = (key, values) => translate(state.language, key, values);

// 窗口标题等内容来自其他程序，一律通过属性写入，不拼接 HTML
function element(tag, props = {}, ...children) {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children);
  return node;
}

function segmented(options, value, onChange) {
  return element(
    'div',
    { className: 'segmented' },
    ...options.map(({ value: option, label, title = '' }) =>
      element('button', {
        textContent: label,
        title,
        ariaPressed: String(option === value),
        onclick: () => onChange(option)
      })
    )
  );
}

function update(patch) {
  window.nsv.updateSettings(patch);
}

function showRange(slider, text) {
  const { min, max, value } = slider;
  slider.style.setProperty('--fill', `${((value - min) / (max - min)) * 100}%`);
  slider.parentElement.querySelector('output').textContent = text;
}

// 只在相关数据变化时重建区域；正在拖动其中的滑块时先不重建
function rebuild(container, data, build) {
  const json = JSON.stringify([data, state.language]);
  if (rendered[container.id] === json) return;
  if (document.activeElement?.type === 'range' && container.contains(document.activeElement)) return;
  rendered[container.id] = json;
  container.replaceChildren(...build());
}

// ---- 主页 ----

function describe() {
  const { settings, active, app, displays, error } = state;
  if (error) return t(error);
  if (displays.length === 1) return t('noScreens');
  if (!settings.auto) return t('manualHint');
  return active && app ? t('forApp', { app: app.replace(/\.exe$/, '') }) : t('waiting');
}

function renderHome() {
  const { settings, active, effect, displays, error } = state;
  $('status').textContent = t(active ? STATUS[effect] : 'idle');
  $('statusNote').textContent = describe();
  $('statusNote').classList.toggle('error', Boolean(error));
  $('toggle').checked = active;
  for (const button of $('modes').children) {
    button.ariaPressed = String(button.dataset.mode === settings.effect);
  }
  // 光效只作用于主屏两侧的屏幕，还有其他副屏时变暗程度仍然有用
  const glow = settings.effect !== 'none';
  $('opacityRow').hidden = glow && displays.every((display) => display.primary || display.ambient);
  $('brightnessRow').hidden = !glow;
  $('blurRow').hidden = settings.effect !== 'mirror';
}

$('toggle').addEventListener('change', (event) => window.nsv.setDimming(event.target.checked));
for (const button of $('modes').children) {
  button.addEventListener('click', () => update({ effect: button.dataset.mode }));
}

// ---- 滑块 ----

const SLIDERS = {
  opacity: (value) => `${value}%`,
  ambientBrightness: (value) => `${value}%`,
  mirrorBlur: (value) => `${value}%`,
  fadeMs: (value) => (value === 0 ? t('off') : t('seconds', { value: (value / 1000).toFixed(1) }))
};

function renderSliders() {
  for (const [key, format] of Object.entries(SLIDERS)) {
    const slider = $(key);
    slider.value = state.settings[key];
    showRange(slider, format(state.settings[key]));
  }
}

for (const key of Object.keys(SLIDERS)) {
  $(key).addEventListener('input', (event) => update({ [key]: Number(event.target.value) }));
}

// ---- 开关 ----

const SWITCHES = { autoMode: 'auto', autoFullscreen: 'autoFullscreen', notifications: 'notifications' };

for (const [id, key] of Object.entries(SWITCHES)) {
  $(id).addEventListener('change', (event) => update({ [key]: event.target.checked }));
}

// ---- 自动 ----

function addApp(exe) {
  const { apps } = state.settings;
  if (!exe || apps.some((app) => app.exe === exe)) return;
  // 添加程序就是希望它自动触发，所以同时打开自动模式
  update({ auto: true, apps: [...apps, { exe, trigger: 'fullscreen', mode: 'dim' }] });
}

function buildApps() {
  const { apps } = state.settings;
  const change = (exe, patch) =>
    update({ apps: apps.map((app) => (app.exe === exe ? { ...app, ...patch } : app)) });

  if (!apps.length) return [element('div', { className: 'empty', textContent: t('noApps') })];
  return apps.map(({ exe, trigger, mode }) => {
    const app = exe.replace(/\.exe$/, '');
    const modes = element(
      'select',
      { ariaLabel: t('modeFor', { app }), onchange: (event) => change(exe, { mode: event.target.value }) },
      ...['dim', 'mirror', 'theater'].map((value) => element('option', { value, textContent: t(value) })),
      element('option', { value: 'off', textContent: t('never') })
    );
    modes.value = mode;

    const row = element('div', { className: 'row' }, element('span', {}, element('b', { textContent: app })));
    if (mode !== 'off') {
      row.append(
        segmented(
          [
            { value: 'fullscreen', label: t('whenFullscreen') },
            { value: 'focus', label: t('whenFocused'), title: t('whenFocusedNote') }
          ],
          trigger,
          (value) => change(exe, { trigger: value })
        )
      );
    }
    const remove = element('button', {
      className: 'icon-button',
      ariaLabel: t('remove', { app }),
      innerHTML: '<svg><use href="#i-close"/></svg>',
      onclick: () => update({ apps: apps.filter((other) => other.exe !== exe) })
    });
    row.append(modes, remove);
    return row;
  });
}

function buildRunningApps() {
  const added = new Set(state.settings.apps.map((app) => app.exe));
  return [
    element('option', { value: '', textContent: t('addApp') }),
    ...state.apps
      .filter(({ exe }) => !added.has(exe))
      .map(({ exe, title }) =>
        element('option', { value: exe, textContent: `${exe.replace(/\.exe$/, '')} · ${title.slice(0, 40)}` })
      )
  ];
}

$('runningApps').addEventListener('change', (event) => addApp(event.target.value));
$('browse').addEventListener('click', async () => addApp(await window.nsv.browseApp()));

// ---- 屏幕 ----

const displaySettings = (id) => state.settings.displays[id] ?? { enabled: true, opacity: null };

function buildMap() {
  const { displays } = state;
  if (!displays.length) return [];
  const left = Math.min(...displays.map((d) => d.x));
  const top = Math.min(...displays.map((d) => d.y));
  const width = Math.max(...displays.map((d) => d.x + d.width)) - left;
  const height = Math.max(...displays.map((d) => d.y + d.height)) - top;
  const area = $('map');
  const scale = Math.min(area.clientWidth / width, MAP_HEIGHT / height);
  area.style.height = `${height * scale}px`;

  return displays.map((display) => {
    const node = element('div', { className: display.primary ? 'primary' : '', textContent: display.name });
    node.append(element('small', { textContent: display.primary ? t('mainScreen') : '' }));
    Object.assign(node.style, {
      left: `${(display.x - left) * scale + (area.clientWidth - width * scale) / 2}px`,
      top: `${(display.y - top) * scale}px`,
      width: `${display.width * scale}px`,
      height: `${display.height * scale}px`,
      opacity: display.primary || displaySettings(display.id).enabled ? 1 : 0.4
    });
    return node;
  });
}

function buildDisplays() {
  const secondary = state.displays.filter((display) => !display.primary);
  if (!secondary.length) return [element('div', { className: 'empty', textContent: t('noScreens') })];

  return secondary.map((display) => {
    const saved = displaySettings(display.id);
    const change = (patch) =>
      update({ displays: { ...state.settings.displays, [display.id]: { ...displaySettings(display.id), ...patch } } });

    const node = element(
      'div',
      { className: 'display' },
      element(
        'label',
        { className: 'row' },
        element(
          'span',
          {},
          element('b', { textContent: display.name }),
          element('small', { textContent: `${display.width} × ${display.height}` })
        ),
        element('input', {
          type: 'checkbox',
          className: 'switch',
          checked: saved.enabled,
          onchange: (event) => change({ enabled: event.target.checked })
        })
      )
    );
    if (!saved.enabled) return node;

    const own = saved.opacity !== null;
    const value = saved.opacity ?? state.settings.opacity;
    const slider = element('input', {
      type: 'range',
      min: 0,
      max: 100,
      value,
      disabled: !own,
      ariaLabel: `${t('opacity')} ${display.name}`
    });
    slider.addEventListener('input', () => {
      showRange(slider, `${slider.value}%`);
      change({ opacity: Number(slider.value) });
    });
    node.append(
      element(
        'div',
        { className: 'row' },
        element('span', { textContent: t('opacity') }),
        segmented(
          [
            { value: false, label: t('follow') },
            { value: true, label: t('own') }
          ],
          own,
          (next) => change({ opacity: next ? value : null })
        ),
        slider,
        element('output')
      )
    );
    showRange(slider, `${value}%`);
    return node;
  });
}

// ---- 快捷键 ----

function buildHotkeys() {
  return Object.entries(HOTKEYS).map(([name, label]) => {
    const active = recording === name;
    const row = element('div', { className: 'row' }, element('span', { textContent: t(label) }));
    if (state.hotkeyErrors.includes(name) && !active) {
      row.append(element('small', { className: 'warn', textContent: t('hotkeyTaken') }));
    }
    row.append(
      element('button', {
        className: `button hotkey${active ? ' recording' : ''}`,
        textContent: active ? t('pressKeys') : state.settings.hotkeys[name] || t('off'),
        onclick: () => {
          recording = name;
          window.nsv.suspendHotkeys(); // 否则已注册的组合键不会传到这个页面
          render(state);
        }
      })
    );
    return row;
  });
}

function stopRecording(accelerator) {
  const name = recording;
  recording = null;
  if (accelerator === undefined) return window.nsv.resumeHotkeys();
  const hotkeys = { ...state.settings.hotkeys };
  // 同一组合只能对应一个功能，后设置的生效
  for (const other of Object.keys(hotkeys)) {
    if (accelerator && hotkeys[other] === accelerator) hotkeys[other] = '';
  }
  update({ hotkeys: { ...hotkeys, [name]: accelerator } });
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

// ---- 框架 ----

function openPage(name) {
  for (const section of document.querySelectorAll('main > section')) section.hidden = section.id !== name;
  for (const button of document.querySelectorAll('nav button')) {
    button.toggleAttribute('aria-current', button.dataset.page === name);
  }
  document.querySelector('main').scrollTop = 0;
  if (name === 'auto') window.nsv.listApps();
  if (state) render(state);
}

for (const button of document.querySelectorAll('nav button')) {
  button.addEventListener('click', () => openPage(button.dataset.page));
}
for (const button of document.querySelectorAll('[data-link]')) {
  button.addEventListener('click', () => window.nsv.openLink(button.dataset.link));
}

function renderTexts() {
  if (rendered.language === state.language) return;
  rendered.language = state.language;
  document.documentElement.lang = state.language === 'zh' ? 'zh-CN' : 'en';
  for (const node of document.querySelectorAll('[data-text]')) node.textContent = t(node.dataset.text);
  for (const node of document.querySelectorAll('[data-label]')) node.ariaLabel = t(node.dataset.label);
}

function render(next) {
  state = next;
  const { settings, displays } = state;
  renderTexts();
  renderHome();
  renderSliders();
  for (const [id, key] of Object.entries(SWITCHES)) $(id).checked = settings[key];
  $('version').textContent = state.version;

  rebuild($('apps'), settings.apps, buildApps);
  rebuild($('runningApps'), [settings.apps, state.apps], buildRunningApps);
  if (!$('screens').hidden) rebuild($('map'), [displays, settings.displays, $('map').clientWidth], buildMap);
  rebuild($('displays'), [displays, settings.displays, settings.opacity], buildDisplays);
  rebuild($('hotkeys'), [settings.hotkeys, state.hotkeyErrors, recording], buildHotkeys);
  rebuild($('language'), settings.language, () => [
    segmented(
      [
        { value: 'system', label: t('system') },
        { value: 'zh', label: '中文' },
        { value: 'en', label: 'English' }
      ],
      settings.language,
      (language) => update({ language })
    )
  ]);
}

window.addEventListener('resize', () => state && render(state));
window.addEventListener('focus', () => $('auto').hidden || window.nsv.listApps());

openPage('home');
window.nsv.onState(render);
window.nsv.getState().then(render);
