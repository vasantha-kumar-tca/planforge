// Child of lib.mjs `run`: executes one shell command with a timeout and kills its whole process tree
// when time runs out (a blocking parent cannot: killing only the shell orphans its children).
// argv: <timeoutMs> <command>. Prints one JSON line { status, output, timedOut }.
import { spawn } from 'node:child_process';
import { killProcessTree } from './lib.mjs';

const [timeoutArg, command] = process.argv.slice(2);
const child = spawn(command, {
  shell: true,
  detached: process.platform !== 'win32', // own process group, so the tree can be killed
  stdio: ['ignore', 'pipe', 'pipe'],
});
let output = '';
let timedOut = false;
child.stdout.on('data', (chunk) => (output += chunk));
child.stderr.on('data', (chunk) => (output += chunk));
const timer = setTimeout(() => {
  timedOut = true;
  killProcessTree(child.pid);
}, Number(timeoutArg));
const finish = (status, extra = '') => {
  clearTimeout(timer);
  console.log(JSON.stringify({ status, output: output + extra, timedOut }));
  process.exit(0);
};
child.on('error', (error) => finish(1, `\n${error.message}`));
child.on('close', (code) => finish(timedOut ? null : code));
