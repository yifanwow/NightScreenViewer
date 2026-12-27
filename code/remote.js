// 外部控制：Stream Deck 插件通过命名管道连接，双方每行一条 JSON。
// 插件 -> 本程序： {"type":"toggle","mode":"dim|mirror|theater"}   已是该模式则关闭，否则切换过去
//                  {"type":"adjust","delta":2}                    旋钮调整遮罩深浅，镜像 / 剧场时调整光效亮度
// 本程序 -> 插件： {"type":"state","mode":"dim|mirror|theater"|null,"opacity":66,"brightness":60,"auto":false}
//                  连接时发一次，之后只在变化时发
const net = require('net');
const readline = require('readline');

const PIPE = '\\\\.\\pipe\\NightScreenViewer';
const MODES = ['dim', 'mirror', 'theater'];
const GESTURE_MS = 1000;

function parseCommand(line) {
  try {
    const { type, mode, delta } = JSON.parse(line);
    if (type === 'toggle' && MODES.includes(mode)) return { type, mode };
    if (type === 'adjust' && Number.isInteger(delta)) return { type, delta };
  } catch {
    // 不是 JSON
  }
  return null;
}

class RemoteServer {
  #clients = new Set();
  #server;
  #state = '';

  constructor(onCommand) {
    this.#server = net.createServer((socket) => {
      this.#clients.add(socket);
      socket.on('error', () => {}); // 对方突然断开，由 close 处理
      socket.on('close', () => this.#clients.delete(socket));
      if (this.#state) socket.write(this.#state);
      readline.createInterface({ input: socket }).on('line', (line) => {
        const command = parseCommand(line);
        if (command) onCommand(command);
      });
    });
    this.#server.on('error', (error) => console.error('Remote control unavailable:', error.message));
  }

  start(onReady, pipe = PIPE) {
    this.#server.listen(pipe, onReady);
  }

  publish(state) {
    const line = `${JSON.stringify({ type: 'state', ...state })}\n`;
    if (line === this.#state) return;
    this.#state = line;
    for (const socket of this.#clients) socket.write(line);
  }

  stop() {
    this.#server.close();
    for (const socket of this.#clients) socket.destroy();
  }
}

// 旋钮：遮罩没开时从 0 开始加深，已开时在当前值上调整。
// 转到 0 就是关闭，并保留这次转动之前的值，下次按下可以恢复。
class Dial {
  #now;
  #last = -Infinity;
  #before = 0;

  constructor(now = Date.now) {
    this.#now = now;
  }

  turn(on, opacity, delta) {
    const time = this.#now();
    if (time - this.#last > GESTURE_MS) this.#before = opacity;
    this.#last = time;
    const value = Math.min(100, Math.max(0, (on ? opacity : 0) + delta));
    return value > 0 ? { on: true, opacity: value } : { on: false, opacity: this.#before };
  }

  // 按下开关后，接下来的转动算新的一次
  reset() {
    this.#last = -Infinity;
  }
}

module.exports = { RemoteServer, Dial, parseCommand };
