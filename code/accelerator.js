// 把键盘事件转换成 Electron 的快捷键写法，如 Ctrl+Alt+D。组合不完整时返回 null。
const NAMED_KEYS = {
  ArrowUp: 'Up',
  ArrowDown: 'Down',
  ArrowLeft: 'Left',
  ArrowRight: 'Right',
  PageUp: 'PageUp',
  PageDown: 'PageDown',
  Home: 'Home',
  End: 'End',
  Insert: 'Insert',
  Delete: 'Delete',
  Space: 'Space',
  Minus: '-',
  Equal: '='
};

function toAccelerator({ code, ctrlKey, altKey, shiftKey, metaKey }) {
  const isFunctionKey = /^F([1-9]|1\d|2[0-4])$/.test(code);
  const key = isFunctionKey ? code : NAMED_KEYS[code] ?? code.match(/^(?:Key|Digit)(.)$/)?.[1];
  // 普通按键必须配合 Ctrl / Alt / Win，否则会影响正常打字
  if (!key || !(isFunctionKey || ctrlKey || altKey || metaKey)) return null;
  return [ctrlKey && 'Ctrl', altKey && 'Alt', shiftKey && 'Shift', metaKey && 'Super', key]
    .filter(Boolean)
    .join('+');
}

if (typeof module !== 'undefined') module.exports = { toAccelerator };
