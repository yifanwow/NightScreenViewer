const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('nsv', {
  getState: () => ipcRenderer.invoke('get-state'),
  onState: (callback) => ipcRenderer.on('state', (_event, state) => callback(state)),
  updateSettings: (patch) => ipcRenderer.send('update-settings', patch),
  setDimming: (on) => ipcRenderer.send('set-dimming', on),
  listApps: () => ipcRenderer.send('list-apps'),
  browseApp: () => ipcRenderer.invoke('browse-app'),
  suspendHotkeys: () => ipcRenderer.send('suspend-hotkeys'),
  resumeHotkeys: () => ipcRenderer.send('resume-hotkeys'),
  openLink: (name) => ipcRenderer.send('open-link', name)
});
