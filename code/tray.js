const { Tray, Menu } = require('electron');
const path = require('path');

function createTray({ show, toggleWindow, setDimming, setAuto, quit }) {
  const tray = new Tray(path.join(__dirname, 'IMG/logo/logo2.ico'));
  let shown = '';

  tray.on('click', toggleWindow);

  function update({ active, settings }) {
    const key = `${active}|${settings.auto}`;
    if (key === shown) return;
    shown = key;
    tray.setToolTip(
      `Night Screen Viewer - ${active ? 'dimming' : 'idle'}${settings.auto ? ' (auto)' : ''}`
    );
    tray.setContextMenu(
      Menu.buildFromTemplate([
        { label: 'Show App', click: show },
        { type: 'separator' },
        { label: 'Dim Screens', type: 'checkbox', checked: active, click: () => setDimming(!active) },
        { label: 'Auto Mode', type: 'checkbox', checked: settings.auto, click: () => setAuto(!settings.auto) },
        { type: 'separator' },
        { label: 'Quit', click: quit }
      ])
    );
  }

  return { update };
}

module.exports = { createTray };
