const test = require('node:test');
const assert = require('node:assert');
const net = require('net');
const readline = require('readline');
const { once } = require('events');
const { RemoteServer, Dial, parseCommand } = require('../remote');

test('commands are validated', () => {
  assert.deepEqual(parseCommand('{"type":"toggle","mode":"mirror","x":1}'), { type: 'toggle', mode: 'mirror' });
  assert.deepEqual(parseCommand('{"type":"adjust","delta":-4}'), { type: 'adjust', delta: -4 });
  for (const bad of ['', 'x', 'null', '{"type":"toggle","mode":"disco"}', '{"type":"adjust","delta":"5"}', '{"type":"quit"}']) {
    assert.equal(parseCommand(bad), null);
  }
});

test('dial starts from zero when off and adjusts the current value when on', () => {
  const dial = new Dial(() => 0);
  assert.deepEqual(dial.turn(false, 66, 2), { on: true, opacity: 2 });
  assert.deepEqual(dial.turn(true, 66, 2), { on: true, opacity: 68 });
  assert.deepEqual(dial.turn(true, 99, 4), { on: true, opacity: 100 });
  assert.equal(dial.turn(false, 66, -2).on, false);
});

test('turning down to zero switches off and keeps the value from before the turn', () => {
  let time = 0;
  const dial = new Dial(() => time);
  let state = { on: true, opacity: 6 };
  for (let i = 0; i < 3; i++, time += 100) state = dial.turn(state.on, state.opacity, -2);
  assert.deepEqual(state, { on: false, opacity: 6 });

  time += 5000;
  state = dial.turn(true, 40, -2);
  time += 5000; // 停顿后算新的一次转动
  assert.deepEqual(dial.turn(true, 38, -50), { on: false, opacity: 38 });

  dial.reset();
  assert.deepEqual(dial.turn(true, 10, -10), { on: false, opacity: 10 });
});

test('server sends the state on connect and on change only, and passes commands on', async (context) => {
  const pipe = `\\\\.\\pipe\\nsv-test-${process.pid}`;
  const commands = [];
  const server = new RemoteServer((command) => commands.push(command));
  context.after(() => server.stop());
  server.publish({ mode: null, opacity: 50 });
  await new Promise((resolve) => server.start(resolve, pipe));

  const socket = net.connect(pipe);
  const lines = [];
  const reader = readline.createInterface({ input: socket }).on('line', (line) => lines.push(JSON.parse(line)));
  await once(reader, 'line');
  server.publish({ mode: null, opacity: 50 });
  server.publish({ mode: 'dim', opacity: 50 });
  await once(reader, 'line');
  assert.deepEqual(lines.map((line) => line.mode), [null, 'dim']);

  socket.write('garbage\n{"type":"toggle","mode":"dim"}\n');
  while (commands.length === 0) await new Promise((resolve) => setTimeout(resolve, 5));
  assert.deepEqual(commands, [{ type: 'toggle', mode: 'dim' }]);
});
