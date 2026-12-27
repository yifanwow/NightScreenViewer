const { globalShortcut } = require('electron');

// 注册全部快捷键，返回注册失败的名称（通常是被其他软件占用）
function registerHotkeys(hotkeys, actions) {
  globalShortcut.unregisterAll();
  const failed = [];
  for (const [name, accelerator] of Object.entries(hotkeys)) {
    if (!accelerator) continue;
    let ok = false;
    try {
      ok = !globalShortcut.isRegistered(accelerator) && globalShortcut.register(accelerator, actions[name]);
    } catch {
      // 组合键格式无效
    }
    if (!ok) failed.push(name);
  }
  return failed;
}

const suspendHotkeys = () => globalShortcut.unregisterAll();

module.exports = { registerHotkeys, suspendHotkeys };
