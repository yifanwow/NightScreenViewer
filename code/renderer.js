// 主页面：只负责展示状态和转发操作，真正的状态在主进程里
const $ = (id) => document.getElementById(id);
const effectBoxes = [$('theater'), $('mirror')];
const slider = $('opacity');

function describe({ settings, active, app, displays, error }) {
  if (error) return error;
  if (displays.length === 1) return 'Connect a second screen to use dimming';
  if (settings.auto && active) return `Dimming for ${app ?? 'a full-screen app'}`;
  if (settings.auto) return 'Waiting for a full-screen app';
  return '';
}

function render(state) {
  const { settings, active } = state;
  $('toggle').checked = active;

  $('auto').textContent = settings.auto ? 'Auto: On' : 'Auto: Off';
  $('auto').classList.toggle('button-on', settings.auto);
  $('auto').classList.toggle('button-off', !settings.auto);

  for (const box of effectBoxes) box.checked = settings.effect === box.dataset.effect;

  if (document.activeElement !== slider || Number(slider.value) !== settings.opacity) {
    slider.value = settings.opacity;
  }
  $('opacityValue').textContent = `${settings.opacity}%`;
  paintSlider(slider);

  // 只有主屏两侧的屏幕时，镜像 / 剧场模式下没有可调的遮罩
  const locked =
    settings.effect !== 'none' && state.displays.every((display) => display.primary || display.ambient);
  $('opacityControls').classList.toggle('disabled', locked);
  slider.disabled = locked;

  $('status').textContent = describe(state);
  $('status').classList.toggle('error', Boolean(state.error));
}

function setOpacity(value) {
  slider.value = value;
  $('opacityValue').textContent = `${slider.value}%`;
  paintSlider(slider);
  window.nsv.updateSettings({ opacity: Number(slider.value) });
}

$('toggle').addEventListener('change', (event) => window.nsv.setDimming(event.target.checked));
$('auto').addEventListener('click', () => {
  window.nsv.updateSettings({ auto: !$('auto').classList.contains('button-on') });
});
for (const box of effectBoxes) {
  box.addEventListener('change', () => {
    window.nsv.updateSettings({ effect: box.checked ? box.dataset.effect : 'none' });
  });
}
slider.addEventListener('input', () => setOpacity(slider.value));
$('decrease').addEventListener('click', () => setOpacity(Number(slider.value) - 5));
$('increase').addEventListener('click', () => setOpacity(Number(slider.value) + 5));

window.nsv.onState(render);
window.nsv.getState().then(render);
