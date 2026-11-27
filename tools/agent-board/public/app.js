// Board shell: connection, state, routing between views, replay and notifications.
import { characterHeadSvg } from './character.js';
import { deriveModel } from './model.js';
import { personaFor } from './persona-generator.js';
import { patchHtml } from './morph.js';
import { initShell, openDrawer, updateFab } from './shell.js';
import { TalkPanel } from './talk.js';
import { escapeHtml, shorten, timeOfDay } from './util.js';
import { renderBoard } from './views/board.js';
import { renderChat } from './views/chat.js';
import { updateFloor } from './views/floor.js';
import { renderInsights } from './views/insights.js';
import { renderOffice } from './views/office.js';
import { renderStandup } from './views/standup.js';
import { renderTeam } from './views/team.js';
import { renderTerminals } from './views/terminals.js';
import { renderTicket } from './views/ticket.js';

// Stateful views keep their DOM between updates (the floor animates agents walking).
const statefulViews = { floor: updateFloor };
const views = {
  floor: null, office: renderOffice, board: renderBoard, chat: renderChat, standup: renderStandup,
  terminals: renderTerminals, team: renderTeam, insights: renderInsights,
};
const MinRenderIntervalMs = 400;
const WaitingNotifyDelayMs = 12_000;

const accessKey = document.querySelector('meta[name="board-key"]').content;
const $ = (id) => document.getElementById(id);

const state = {
  roster: { mainAgent: 'main', members: [], seats: {} },
  repoRoot: '',
  sessions: [],
  sessionId: null,
  follow: true,
  events: [],
  cutoff: null,
  replayTimer: null,
  loaded: false,
};
const ui = { view: localStorage.getItem('board:view') ?? 'floor', showChatter: true, terminalAgent: null, standupDay: null, ticketKey: null };

let socket;
let renderQueued = false;
let lastRender = 0;
let waitingTimer = null;
let model = null;

const talk = new TalkPanel({
  terminal: $('talk-terminal'), start: $('talk-start'), stop: $('talk-stop'),
  status: $('talk-status'), sessionsToggle: $('talk-sessions-toggle'),
  sessionsPanel: $('talk-sessions'), sessionsClose: $('talk-sessions-close'),
  sessionsList: $('talk-sessions-list'),
}, send);

initShell();
connect();
wireControls();
selectView(ui.view);

// ---------------------------------------------------------------- Connection

function connect() {
  socket = new WebSocket(`ws://${location.host}/ws?k=${accessKey}`);
  socket.addEventListener('open', () => {
    setConnection('live', 'online');
    talk.resize();
  });
  socket.addEventListener('close', () => {
    setConnection('reconnecting…', '');
    setTimeout(connect, 2000);
  });
  socket.addEventListener('message', (event) => onMessage(JSON.parse(event.data)));
}

function send(message) {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
}

function onMessage(message) {
  switch (message.type) {
    case 'hello':
      state.roster = message.roster;
      state.repoRoot = message.repoRoot;
      $('repo-name').textContent = message.repoName;
      showTalkAvatar();
      updateSessions(message.sessions);
      break;
    case 'sessions':
      updateSessions(message.sessions);
      break;
    case 'snapshot':
      state.sessionId = message.sessionId;
      state.events = message.events;
      state.loaded = true;
      $('session-select').value = message.sessionId ?? '';
      queueRender();
      break;
    case 'events':
      if (message.sessionId === state.sessionId) {
        state.events.push(...message.events);
        watchForAttention(message.events);
        queueRender();
      }
      break;
    case 'term-data':
      talk.write(message.data);
      break;
    case 'term-status':
      talk.setRunning(message.running, message.exitCode);
      updateFab({ running: message.running });
      break;
    case 'claude-account':
      renderAccountInfo(message.account);
      break;
    default:
      break;
  }
}

function showTalkAvatar() {
  const persona = leadPersona();
  $('talk-avatar').innerHTML = characterHeadSvg(persona);
  $('talk-avatar').style.setProperty('--c', persona.color);
  $('talk-name').textContent = persona.nickname;
  $('talk-role').textContent = state.roster.mainAgent === 'main' ? 'main session' : state.roster.mainAgent;
  $('talk-fab').setAttribute('aria-label', `Talk to ${persona.nickname}`);
  updateFab({ avatarHtml: characterHeadSvg(persona), color: persona.color });
}

function leadPersona() {
  const main = state.roster.members.find((m) => m.name === state.roster.mainAgent);
  return main?.persona ?? personaFor(state.roster.mainAgent);
}

/** Connected: a quiet green dot. Disconnected: a visible "reconnecting…" pill. */
function setConnection(text, className) {
  const connected = className === 'online';
  $('connection').textContent = connected ? '' : text;
  $('connection').className = `pill conn ${className}`;
  $('connection').title = connected ? 'Connected to the board server' : 'Connection lost, reconnecting';
  $('connection').setAttribute('aria-label', connected ? 'Connected' : text);
}

function updateSessions(sessions) {
  state.sessions = sessions;
  talk.setSessions(sessions);
  const select = $('session-select');
  select.innerHTML = sessions.length
    ? sessions.map((s) => {
      const label = shorten(s.title || s.preview || s.id.slice(0, 8), 44);
      return `<option value="${escapeHtml(s.id)}">${escapeHtml(label)} · ${timeOfDay(s.updatedAt)}</option>`;
    }).join('')
    : '<option value="">No sessions yet</option>';
  select.value = state.sessionId ?? '';
}

// ---------------------------------------------------------------- Rendering

function queueRender() {
  if (renderQueued) return;
  renderQueued = true;
  const wait = Math.max(0, MinRenderIntervalMs - (performance.now() - lastRender));
  setTimeout(() => requestAnimationFrame(render), wait);
}

function render() {
  renderQueued = false;
  lastRender = performance.now();
  model = deriveModel(state.events, { roster: state.roster, cutoff: state.cutoff, repoRoot: state.repoRoot });

  const root = $('view');
  if (!state.loaded) {
    root.dataset.mounted = 'loading';
    root.innerHTML = loadingView();
    return;
  }
  if (statefulViews[ui.view]) {
    statefulViews[ui.view](root, model, ui);
    renderModal();
    updateReplayUi();
    return;
  }
  mountView(root);
  renderModal();
  updateReplayUi();
}

function loadingView() {
  return `
    <section class="view loading-view" aria-busy="true">
      <div class="loading-title"><span class="spinner" aria-hidden="true"></span> Reading the team's transcripts…</div>
      <div class="skeleton tall"></div>
      <div class="skeleton-row"><div class="skeleton"></div><div class="skeleton"></div><div class="skeleton"></div></div>
    </section>`;
}

/**
 * Switching views replaces the DOM once; live updates of the same view patch it in place so
 * scroll positions (board columns, chat, terminal), open sections and focus survive.
 */
function mountView(root) {
  const html = views[ui.view](model, ui);
  const mounted = `${ui.view}|${state.sessionId}`; // another session is a new conversation: start at its latest
  if (root.dataset.mounted !== mounted) {
    root.dataset.mounted = mounted;
    root.innerHTML = html;
    scrollToLatest(root);
    return;
  }
  const followLatest = new Set([...root.querySelectorAll('[data-scroll]')].filter(isNearBottom).map((el) => el.dataset.scroll));
  patchHtml(root, html);
  for (const el of root.querySelectorAll('[data-scroll]')) {
    if (followLatest.has(el.dataset.scroll)) el.scrollTop = el.scrollHeight;
  }
}

function scrollToLatest(root) {
  for (const el of root.querySelectorAll('[data-scroll]')) el.scrollTop = el.scrollHeight;
}

function isNearBottom(el) {
  return el.scrollHeight - el.scrollTop - el.clientHeight < 60;
}

/** The ticket modal is created once per ticket; later updates patch its content in place. */
function renderModal() {
  const root = $('modal-root');
  const ticket = ui.ticketKey && model.tickets.find((t) => t.key === ui.ticketKey);
  if (!ticket) {
    root.dataset.ticket = '';
    root.innerHTML = '';
    return;
  }
  const html = renderTicket(ticket, model);
  const mounted = `${state.sessionId}|${ticket.key}`;
  if (root.dataset.ticket === mounted) {
    patchHtml(root, html);
    return;
  }
  root.dataset.ticket = mounted;
  root.innerHTML = html;
}

function selectView(view) {
  ui.view = view in views ? view : 'floor';
  localStorage.setItem('board:view', ui.view);
  document.querySelectorAll('.nav button').forEach((b) => {
    const active = b.dataset.view === ui.view;
    b.classList.toggle('active', active);
    if (active) b.setAttribute('aria-current', 'page');
    else b.removeAttribute('aria-current');
  });
  $('view').scrollTop = 0;
  $('view').classList.add('view-enter');
  clearTimeout(selectView.enterTimer);
  selectView.enterTimer = setTimeout(() => $('view').classList.remove('view-enter'), 700);
  queueRender();
}

// ---------------------------------------------------------------- Controls

function wireControls() {
  document.querySelector('.nav').addEventListener('click', (event) => {
    const button = event.target.closest('button[data-view]');
    if (button) selectView(button.dataset.view);
  });

  document.addEventListener('click', (event) => {
    const target = event.target.closest('[data-action]');
    if (!target) return;
    if (target.dataset.action === 'close-modal' && event.target.closest('[data-stop]') && !event.target.closest('button')) return;
    const actions = {
      'open-ticket': () => { ui.ticketKey = target.dataset.ticket; event.stopPropagation(); },
      'close-modal': () => { ui.ticketKey = null; },
      'open-terminal': () => { ui.terminalAgent = target.dataset.agent; selectView('terminals'); },
      'select-terminal': () => { ui.terminalAgent = target.dataset.agent; },
      'standup-day': () => { ui.standupDay = target.dataset.day; },
    };
    actions[target.dataset.action]?.();
    queueRender();
  });

  // Double-clicking a character on the office floor opens that agent's terminal.
  window.addEventListener('board:open-terminal', (event) => {
    ui.terminalAgent = event.detail;
    selectView('terminals');
  });

  document.addEventListener('change', (event) => {
    if (event.target.dataset.action === 'toggle-chatter') {
      ui.showChatter = event.target.checked;
      queueRender();
    }
  });

  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && !$('account-popover').hidden) {
      closeAccountPopover();
      return;
    }
    if (event.key === 'Escape' && ui.ticketKey) {
      ui.ticketKey = null;
      queueRender();
    }
  });

  document.addEventListener('click', (event) => {
    if (!$('account-popover').hidden && !event.target.closest('#account-popover') && !event.target.closest('#account-button')) {
      closeAccountPopover();
    }
  });

  $('account-button').addEventListener('click', () => {
    if ($('account-popover').hidden) openAccountPopover();
    else closeAccountPopover();
  });
  $('account-refresh').addEventListener('click', requestAccountInfo);
  $('account-close').addEventListener('click', closeAccountPopover);

  $('session-select').addEventListener('change', (event) => {
    state.follow = false;
    $('follow-latest').checked = false;
    stopReplay();
    send({ type: 'subscribe', sessionId: event.target.value, follow: false });
  });
  $('follow-latest').addEventListener('change', (event) => {
    state.follow = event.target.checked;
    send({ type: 'subscribe', sessionId: $('session-select').value, follow: state.follow });
  });

  $('replay-slider').addEventListener('input', (event) => {
    stopReplay(false);
    setCutoffFromSlider(Number(event.target.value));
  });
  $('replay-play').addEventListener('click', toggleReplay);
  $('replay-label').addEventListener('click', () => { stopReplay(); state.cutoff = null; queueRender(); });

  $('notify-button').addEventListener('click', async () => {
    if ('Notification' in window) {
      const permission = await Notification.requestPermission();
      $('notify-button').textContent = permission === 'granted' ? '🔔' : '🔕';
      $('notify-button').title = permission === 'granted' ? 'Notifications on' : 'Notifications blocked by the browser';
      $('notify-button').setAttribute('aria-pressed', String(permission === 'granted'));
    }
  });

  setInterval(() => { if (!state.cutoff) queueRender(); }, 5000); // keeps "x ago" and statuses fresh
}

// ---------------------------------------------------------------- Replay

function sessionRange() {
  if (!state.events.length) return null;
  return { from: state.events[0].ts, to: state.events.at(-1).ts };
}

function setCutoffFromSlider(value) {
  const range = sessionRange();
  if (!range) return;
  state.cutoff = value >= 1000 ? null : range.from + ((range.to - range.from) * value) / 1000;
  queueRender();
}

function toggleReplay() {
  if (state.replayTimer) return stopReplay(false);
  const range = sessionRange();
  if (!range) return undefined;
  if (!state.cutoff) state.cutoff = range.from;
  const step = Math.max(1000, (range.to - range.from) / 400);
  state.replayTimer = setInterval(() => {
    state.cutoff += step;
    if (state.cutoff >= range.to) stopReplay();
    queueRender();
  }, 120);
  $('replay-play').textContent = '⏸';
  return undefined;
}

function stopReplay(goLive = true) {
  clearInterval(state.replayTimer);
  state.replayTimer = null;
  $('replay-play').textContent = '▶';
  if (goLive) state.cutoff = null;
}

function updateReplayUi() {
  const range = sessionRange();
  const label = $('replay-label');
  if (!state.cutoff || !range) {
    $('replay-slider').value = 1000;
    label.textContent = '● Live';
    label.className = 'pill live';
    return;
  }
  $('replay-slider').value = Math.round(((state.cutoff - range.from) / Math.max(1, range.to - range.from)) * 1000);
  label.textContent = `⏪ ${timeOfDay(state.cutoff)} · back to live`;
  label.className = 'pill replaying';
}

// ---------------------------------------------------------------- Notifications

function watchForAttention(fresh) {
  const main = state.roster.mainAgent;
  const question = fresh.find((e) => e.agent === main && e.kind === 'tool' && e.name === 'AskUserQuestion');
  if (question) notify(`${leadPersona().avatar} ${leadPersona().nickname} has a question for you`, question.summary);

  const lastMain = [...fresh].reverse().find((e) => e.agent === main && e.kind !== 'usage');
  if (lastMain?.kind === 'say') {
    clearTimeout(waitingTimer);
    waitingTimer = setTimeout(() => {
      const latest = [...state.events].reverse().find((e) => e.agent === main && e.kind !== 'usage' && e.kind !== 'stop-check');
      if (latest?.id === lastMain.id) notify(`${leadPersona().avatar} ${leadPersona().nickname} is waiting for you`, lastMain.text.slice(0, 140));
    }, WaitingNotifyDelayMs);
  }
}

function notify(title, body) {
  if (document.hidden && 'Notification' in window && Notification.permission === 'granted') {
    const notification = new Notification(title, { body });
    notification.addEventListener('click', () => {
      window.focus();
      openDrawer();
    });
  }
}

// ---------------------------------------------------------------- Claude account

function openAccountPopover() {
  $('account-popover').hidden = false;
  $('account-button').setAttribute('aria-expanded', 'true');
  requestAccountInfo();
}

function closeAccountPopover() {
  $('account-popover').hidden = true;
  $('account-button').setAttribute('aria-expanded', 'false');
}

function requestAccountInfo() {
  $('account-body').innerHTML = '<div class="account-loading"><span class="spinner" aria-hidden="true"></span> Checking Claude account…</div>';
  send({ type: 'claude-account' });
}

function renderAccountInfo(account) {
  const body = $('account-body');
  if (!account) {
    body.innerHTML = '<p class="muted small">Could not load account status.</p>';
    return;
  }
  if (account.error) {
    body.innerHTML = `
      <span class="pill replaying">Unavailable</span>
      <p class="account-error">${escapeHtml(account.error)}</p>`;
    return;
  }
  if (!account.loggedIn) {
    body.innerHTML = `
      <span class="pill">Not signed in</span>
      <p class="muted small">Start a session in the Talk panel or run <code>claude auth login</code> to sign in.</p>`;
    return;
  }
  const rows = [
    ['Account', account.email],
    ['Name', account.displayName],
    ['Plan', account.subscriptionType],
    ['Organization', account.orgName],
    ['Auth method', account.authMethod],
    ['Provider', account.apiProvider],
  ].filter(([, value]) => Boolean(value));

  const details = rows.length
    ? `<dl class="account-details">${rows.map(([k, v]) => `<div><dt>${escapeHtml(k)}</dt><dd>${escapeHtml(v)}</dd></div>`).join('')}</dl>`
    : '<p class="muted small">Signed in with Claude Code CLI.</p>';

  body.innerHTML = `<span class="pill online">Signed in</span>${details}`;
}
