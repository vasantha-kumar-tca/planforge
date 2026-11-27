// Agent board: a local web page to watch a repository's Claude Code agent team and talk to its
// main agent. Works with any repository (see README). Read-only towards the project; it never
// changes code, settings or transcripts.
//
//   node server.mjs [--project <path>] [--port 4747] [--no-open]
import { exec } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { WebSocketServer } from 'ws';
import { loadBoardConfig } from './lib/board-config.mjs';
import { getClaudeAccount } from './lib/claude-account.mjs';
import { resolveProjectRoot } from './lib/project.mjs';
import { loadRoster } from './lib/roster.mjs';
import { createAccessKey, isAllowedHost, isAllowedOrigin, isValidKey } from './lib/security.mjs';
import { ClaudeTerminal } from './lib/terminal.mjs';
import { SessionTail, listSessions, projectTranscriptDir } from './lib/transcripts.mjs';

const boardDir = path.dirname(fileURLToPath(import.meta.url));
const publicDir = path.join(boardDir, 'public');
const PollIntervalMs = 1000;
const SessionListIntervalMs = 4000;

const options = parseArgs(process.argv.slice(2));
const repoRoot = resolveProjectRoot({ explicit: options.project, startDirs: [process.cwd(), boardDir] });
const transcriptDir = projectTranscriptDir(repoRoot);
const config = loadBoardConfig(repoRoot);
const title = config.title ?? path.basename(repoRoot);
const accessKey = createAccessKey();
const roster = loadRoster(repoRoot, config);
const terminal = new ClaudeTerminal({ cwd: repoRoot, agent: roster.mainAgent === 'main' ? null : roster.mainAgent });
const tails = new Map(); // sessionId -> SessionTail
const clients = new Set(); // { socket, sessionId, follow }

const vendorFiles = {
  '/vendor/xterm.js': 'node_modules/@xterm/xterm/lib/xterm.js',
  '/vendor/xterm.css': 'node_modules/@xterm/xterm/css/xterm.css',
  '/vendor/addon-fit.js': 'node_modules/@xterm/addon-fit/lib/addon-fit.js',
};
// Whole vendor folders served read-only (the rounded Nunito font and its subsets).
const vendorDirs = {
  '/vendor/nunito/': 'node_modules/@fontsource-variable/nunito/',
};
const contentTypes = {
  '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml',
  '.woff2': 'font/woff2', '.woff': 'font/woff',
};

const server = http.createServer(handleHttp);
const sockets = new WebSocketServer({ noServer: true });
server.on('upgrade', handleUpgrade);
listen(options.port);

setInterval(pollTails, PollIntervalMs);
setInterval(broadcastSessions, SessionListIntervalMs);
terminal.subscribe((message) => {
  const payload = message.type === 'data'
    ? { type: 'term-data', data: message.data }
    : { type: 'term-status', running: message.running, exitCode: message.exitCode ?? null };
  broadcast(payload);
});

// ---------------------------------------------------------------- HTTP

function handleHttp(request, response) {
  const port = server.address().port;
  if (!isAllowedHost(request.headers.host, port)) {
    return send(response, 403, 'text/plain', 'Forbidden');
  }
  const url = new URL(request.url, `http://${request.headers.host}`);

  if (url.pathname === '/') {
    if (!isValidKey(url.searchParams.get('k'), accessKey)) {
      return send(response, 401, 'text/plain', 'Open the board with the link printed by the launcher.');
    }
    const html = fs
      .readFileSync(path.join(publicDir, 'index.html'), 'utf8')
      .replace('__BOARD_KEY__', accessKey)
      .replace('__BOARD_TITLE__', escapeHtml(title));
    return send(response, 200, 'text/html', html);
  }
  if (vendorFiles[url.pathname]) {
    return sendFile(response, path.join(boardDir, vendorFiles[url.pathname]));
  }
  const vendorPrefix = Object.keys(vendorDirs).find((prefix) => url.pathname.startsWith(prefix));
  if (vendorPrefix) {
    const base = path.join(boardDir, vendorDirs[vendorPrefix]);
    const file = path.normalize(path.join(base, url.pathname.slice(vendorPrefix.length)));
    return file.startsWith(base) ? sendFile(response, file) : send(response, 404, 'text/plain', 'Not found');
  }
  const filePath = path.normalize(path.join(publicDir, url.pathname));
  if (!filePath.startsWith(publicDir + path.sep)) {
    return send(response, 404, 'text/plain', 'Not found');
  }
  return sendFile(response, filePath);
}

function sendFile(response, filePath) {
  if (!fs.existsSync(filePath) || !fs.statSync(filePath).isFile()) {
    return send(response, 404, 'text/plain', 'Not found');
  }
  return send(response, 200, contentTypes[path.extname(filePath)] ?? 'application/octet-stream', fs.readFileSync(filePath));
}

function send(response, status, type, body) {
  response.writeHead(status, {
    'Content-Type': `${type}; charset=utf-8`,
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
    'Content-Security-Policy': "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'",
  });
  response.end(body);
}

// ---------------------------------------------------------------- WebSocket

function handleUpgrade(request, socket, head) {
  const port = server.address().port;
  const url = new URL(request.url, `http://${request.headers.host}`);
  const allowed = url.pathname === '/ws'
    && isAllowedHost(request.headers.host, port)
    && isAllowedOrigin(request.headers.origin, port)
    && isValidKey(url.searchParams.get('k'), accessKey);
  if (!allowed) {
    socket.write('HTTP/1.1 403 Forbidden\r\n\r\n');
    socket.destroy();
    return;
  }
  sockets.handleUpgrade(request, socket, head, (ws) => onConnection(ws));
}

function onConnection(socket) {
  const client = { socket, sessionId: null, follow: true };
  clients.add(client);
  socket.on('close', () => clients.delete(client));
  socket.on('message', (raw) => {
    let message;
    try {
      message = JSON.parse(raw.toString());
    } catch {
      return;
    }
    handleClientMessage(client, message);
  });

  sendTo(client, { type: 'hello', roster, repoRoot, repoName: title, sessions: listSessions(transcriptDir) });
  sendTo(client, { type: 'term-status', running: terminal.isRunning, exitCode: null });
  if (terminal.scrollback) {
    sendTo(client, { type: 'term-data', data: terminal.scrollback });
  }
  subscribe(client, null, true);
}

function handleClientMessage(client, message) {
  switch (message.type) {
    case 'subscribe':
      return subscribe(client, message.sessionId ?? null, message.follow !== false);
    case 'term-start':
      return terminal.start({
        resume: Boolean(message.resume),
        sessionId: typeof message.sessionId === 'string' ? message.sessionId : null,
      });
    case 'term-stop':
      return terminal.stop();
    case 'term-input':
      return typeof message.data === 'string' && terminal.write(message.data);
    case 'term-resize':
      return terminal.resize(message.cols, message.rows);
    case 'claude-account':
      return getClaudeAccount().then((account) => sendTo(client, { type: 'claude-account', account }));
    default:
      return undefined;
  }
}

function subscribe(client, sessionId, follow) {
  const target = follow ? listSessions(transcriptDir)[0]?.id ?? null : sessionId;
  client.follow = follow;
  client.sessionId = target;
  if (!target) {
    return sendTo(client, { type: 'snapshot', sessionId: null, events: [] });
  }
  const tail = tailFor(target);
  tail.poll();
  sendTo(client, { type: 'snapshot', sessionId: target, events: tail.events });
}

// ---------------------------------------------------------------- Live updates

function tailFor(sessionId) {
  if (!tails.has(sessionId)) {
    tails.set(sessionId, new SessionTail(transcriptDir, sessionId, roster.mainAgent));
  }
  return tails.get(sessionId);
}

function pollTails() {
  const watched = new Set([...clients].map((c) => c.sessionId).filter(Boolean));
  for (const sessionId of watched) {
    let fresh;
    try {
      fresh = tailFor(sessionId).poll();
    } catch (error) {
      console.error(`Could not read session ${sessionId}:`, error.message);
      continue;
    }
    if (fresh.length > 0) {
      for (const client of clients) {
        if (client.sessionId === sessionId) {
          sendTo(client, { type: 'events', sessionId, events: fresh });
        }
      }
    }
  }
}

function broadcastSessions() {
  const sessions = listSessions(transcriptDir);
  broadcast({ type: 'sessions', sessions });
  const newest = sessions[0]?.id;
  for (const client of clients) {
    if (client.follow && newest && client.sessionId !== newest) {
      subscribe(client, null, true);
    }
  }
}

function broadcast(payload) {
  for (const client of clients) {
    sendTo(client, payload);
  }
}

function sendTo(client, payload) {
  if (client.socket.readyState === client.socket.OPEN) {
    client.socket.send(JSON.stringify(payload));
  }
}

// ---------------------------------------------------------------- Startup

function listen(port, attemptsLeft = 10) {
  server.once('error', (error) => {
    if (error.code === 'EADDRINUSE' && attemptsLeft > 0) {
      listen(port + 1, attemptsLeft - 1);
    } else {
      console.error(`Agent board could not start: ${error.message}`);
      process.exit(1);
    }
  });
  server.listen(port, '127.0.0.1', () => {
    const url = `http://127.0.0.1:${server.address().port}/?k=${accessKey}`;
    console.log(`\n  🏢 ${title} agent board is running.\n\n  Open: ${url}\n\n  Project:  ${repoRoot}\n  Watching: ${transcriptDir}\n  Close this window to stop the board.\n`);
    if (options.open) {
      openBrowser(url);
    }
  });
}

function openBrowser(url) {
  const command = process.platform === 'win32' ? `start "" "${url}"` : process.platform === 'darwin' ? `open "${url}"` : `xdg-open "${url}"`;
  exec(command);
}

function parseArgs(args) {
  const valueOf = (flag) => {
    const index = args.indexOf(flag);
    return index >= 0 ? args[index + 1] : undefined;
  };
  return {
    project: valueOf('--project') || undefined,
    port: Number(valueOf('--port')) || 4747,
    open: !args.includes('--no-open'),
  };
}

function escapeHtml(value) {
  return String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
}

process.on('SIGINT', () => {
  terminal.stop();
  process.exit(0);
});
