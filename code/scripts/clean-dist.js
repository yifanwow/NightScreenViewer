// 只保留当前版本的打包结果。正在运行的旧版本会跳过，等它退出后再执行一次即可。
const fs = require('fs');
const path = require('path');
const { version } = require('../package.json');

const dist = path.join(__dirname, '../dist');
if (!fs.existsSync(path.join(dist, version))) {
  console.error(`dist/${version} does not exist, nothing was removed`);
  process.exit(1);
}

for (const name of fs.readdirSync(dist)) {
  if (name === version) continue;
  const source = path.join(dist, name);
  // 里面有文件正在使用时改名会失败，借此避免删掉运行中程序的一半文件
  const doomed = name.startsWith('.removing-') ? source : path.join(dist, `.removing-${name}`);
  try {
    if (doomed !== source) fs.renameSync(source, doomed);
    fs.rmSync(doomed, { recursive: true, force: true });
    console.log(`Removed ${name}`);
  } catch (error) {
    console.warn(`Skipped ${name}: ${error.code === 'EBUSY' || error.code === 'EPERM' ? 'still in use' : error.message}`);
  }
}
