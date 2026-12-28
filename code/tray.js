const { Tray, Menu, nativeTheme } = require('electron');
const path = require('path');

function createTray({ show, toggleWindow, setDimming, setAuto, quit }) {
  // 任务栏的深浅和应用的深浅是两个独立的系统设置，这里跟随任务栏
  const icon = () =>
    path.join(__dirname, `IMG/logo/tray-${nativeTheme.shouldUseDarkColorsForSystemIntegratedUI ? 'dark' : 'light'}.ico`);
  const tray = new Tray(icon());
  nativeTheme.on('updated', () => tray.setImage(icon()));
  let shown = '';

  tray.setToolTip('Night Screen Viewer');
  tray.on('click', toggleWindow);

  function update({ active, settings, language }, t) {
    const key = `${active}|${settings.auto}|${language}`;
    if (key === shown) return;
    shown = key;
    tray.setContextMenu(
      Menu.buildFromTemplate([
        { label: t('trayShow'), click: show },
        { type: 'separator' },
        { label: t('trayDim'), type: 'checkbox', checked: active, click: () => setDimming(!active) },
        { label: t('trayAuto'), type: 'checkbox', checked: settings.auto, click: () => setAuto(!settings.auto) },
        { type: 'separator' },
        { label: t('trayQuit'), click: quit }
      ])
    );
  }

  return { update };
}

module.exports = { createTray };
