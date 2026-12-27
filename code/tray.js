const { Tray, Menu } = require('electron');
const path = require('path');

function createTray({ show, toggleWindow, setDimming, setAuto, quit }) {
  const tray = new Tray(path.join(__dirname, 'IMG/logo/logo2.ico'));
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
