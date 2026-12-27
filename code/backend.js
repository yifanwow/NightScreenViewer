// 启动 C# 后端并通过 stdin / stdout 收发 JSON（每行一条）。
// 前端退出时 stdin 关闭，后端会自行退出并移除遮罩。
const { EventEmitter } = require('events');
const { spawn } = require('child_process');
const readline = require('readline');

const RESTART_MS = 1000;
const MAX_RESTARTS = 5;
const STABLE_MS = 30000; // 稳定运行这么久之后，重新计算重启次数

class Backend extends EventEmitter {
  #executable;
  #process = null;
  #restarts = 0;
  #stopped = false;

  constructor(executable) {
    super();
    this.#executable = executable;
  }

  start() {
    const startedAt = Date.now();
    const child = spawn(this.#executable, [], { windowsHide: true, stdio: ['pipe', 'pipe', 'ignore'] });
    this.#process = child;

    child.once('spawn', () => this.emit('started'));
    child.stdin.on('error', () => {}); // 后端退出瞬间的写入失败，由 close 事件处理

    readline.createInterface({ input: child.stdout }).on('line', (line) => {
      try {
        this.emit('message', JSON.parse(line));
      } catch {
        console.error('Unexpected backend output:', line);
      }
    });

    let finished = false;
    const onExit = (reason) => {
      if (finished) return;
      finished = true;
      this.#process = null;
      if (this.#stopped) return;
      if (Date.now() - startedAt > STABLE_MS) this.#restarts = 0;
      this.emit('exited', reason);
      if (this.#restarts++ < MAX_RESTARTS) {
        setTimeout(() => this.#stopped || this.start(), RESTART_MS);
      }
    };
    child.once('error', (error) => onExit(error.message));
    child.once('close', (code) => onExit(`exit code ${code}`));
  }

  send(message) {
    if (this.#process?.stdin.writable) this.#process.stdin.write(`${JSON.stringify(message)}\n`);
  }

  stop() {
    this.#stopped = true;
    this.#process?.stdin.end();
  }
}

module.exports = { Backend };
