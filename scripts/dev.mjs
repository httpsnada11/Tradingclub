import { spawn } from 'node:child_process';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const rootDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const isWindows = process.platform === 'win32';

const colors = {
  reset: '\x1b[0m',
  backend: '\x1b[36m', // cyan
  customer: '\x1b[32m', // green
  admin: '\x1b[35m', // magenta
  err: '\x1b[31m', // red
};

const services = [
  {
    name: 'backend',
    label: 'backend  ',
    color: colors.backend,
    cwd: rootDir,
    command: 'dotnet',
    args: ['run', '--project', 'backend', '--launch-profile', 'http'],
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development' },
  },
  {
    name: 'customer',
    label: 'customer ',
    color: colors.customer,
    cwd: path.join(rootDir, 'apps', 'customer-web'),
    command: process.execPath,
    args: ['node_modules/@angular/cli/bin/ng.js', 'serve'],
    env: process.env,
  },
  {
    name: 'admin',
    label: 'admin    ',
    color: colors.admin,
    cwd: path.join(rootDir, 'apps', 'admin-web'),
    command: process.execPath,
    args: ['node_modules/@angular/cli/bin/ng.js', 'serve'],
    env: process.env,
  },
];

const children = [];
let shuttingDown = false;

function prefixStream(stream, prefix, isError = false) {
  let buffer = '';
  stream.on('data', (chunk) => {
    buffer += chunk.toString();
    const lines = buffer.split(/\r?\n/);
    buffer = lines.pop() ?? '';
    for (const line of lines) {
      const out = isError ? process.stderr : process.stdout;
      out.write(`${prefix} ${line}\n`);
    }
  });
  stream.on('end', () => {
    if (buffer.length > 0) {
      const out = isError ? process.stderr : process.stdout;
      out.write(`${prefix} ${buffer}\n`);
    }
  });
}

function killTree(pid) {
  if (!pid) return;
  if (isWindows) {
    spawn('taskkill', ['/pid', String(pid), '/T', '/F'], {
      stdio: 'ignore',
      windowsHide: true,
    });
  } else {
    try {
      process.kill(-pid, 'SIGTERM');
    } catch {
      try {
        process.kill(pid, 'SIGTERM');
      } catch {
        // already exited
      }
    }
  }
}

function shutdown(exitCode = 0) {
  if (shuttingDown) return;
  shuttingDown = true;
  console.log('\nStopping all Tradingclub services...');
  for (const child of children) {
    killTree(child.pid);
  }
  setTimeout(() => process.exit(exitCode), 500);
}

console.log('Starting Tradingclub in one terminal (Ctrl+C to stop all):');
console.log('  - backend  -> http://localhost:5280');
console.log('  - customer -> http://localhost:4200');
console.log('  - admin    -> http://localhost:4300\n');

for (const svc of services) {
  const child = spawn(svc.command, svc.args, {
    cwd: svc.cwd,
    env: svc.env,
    stdio: ['ignore', 'pipe', 'pipe'],
    windowsHide: true,
    detached: !isWindows,
    shell: false,
  });

  children.push(child);

  const prefix = `${svc.color}[${svc.label}]${colors.reset}`;
  const errPrefix = `${svc.color}[${svc.label}]${colors.err}`;
  prefixStream(child.stdout, prefix);
  prefixStream(child.stderr, `${errPrefix}${colors.reset}`, true);

  child.on('error', (err) => {
    console.error(`${prefix} failed to start: ${err.message}`);
  });

  child.on('exit', (code, signal) => {
    if (!shuttingDown) {
      console.log(`${prefix} exited (code=${code ?? 'null'}, signal=${signal ?? 'none'})`);
      if (code && code !== 0) {
        shutdown(code);
      }
    }
  });
}

process.on('SIGINT', () => shutdown(0));
process.on('SIGTERM', () => shutdown(0));
