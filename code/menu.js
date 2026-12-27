const { Menu } = require('electron');

function createMenu({ openPage, openExternal, quit }) {
  Menu.setApplicationMenu(
    Menu.buildFromTemplate([
      { label: 'Main Page  |', click: () => openPage('index.html') },
      { label: 'Setting  |', click: () => openPage('settings.html') },
      {
        label: 'Author  |',
        click: () => {
          openExternal('https://yifanovo.com');
          openPage('author.html');
        }
      },
      {
        label: 'Document  |',
        click: () => openExternal('https://github.com/yifanwow/NightScreenViewer')
      },
      { label: 'Exit', click: quit }
    ])
  );
}

module.exports = { createMenu };
