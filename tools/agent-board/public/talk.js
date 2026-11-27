// "Talk to the main agent" panel: a real Claude Code terminal (xterm.js) with direct keyboard
// interaction and a picker to resume any previous session.
import { dayKey, dayLabel, escapeHtml, shorten, timeOfDay } from './util.js';

export class TalkPanel {
  #terminal;
  #fit;
  #send;
  #elements;
  #running = false;
  #hasOutput = false;
  #pickerOpen = true;
  #sessions = [];

  constructor(elements, send) {
    this.#elements = elements;
    this.#send = send;
    this.#terminal = new window.Terminal({
      cursorBlink: true,
      fontFamily: 'Cascadia Mono, Consolas, "Courier New", monospace',
      fontSize: 13,
      scrollback: 5000,
      theme: { background: '#1e1b2e', foreground: '#e9e6f5', cursor: '#f97316' },
    });
    this.#fit = new window.FitAddon.FitAddon();
    this.#terminal.loadAddon(this.#fit);
    this.#terminal.open(elements.terminal);
    this.#terminal.onData((data) => this.#send({ type: 'term-input', data }));
    elements.terminal.addEventListener('click', () => this.focus());
    new ResizeObserver(() => requestAnimationFrame(() => this.resize())).observe(elements.terminal);
    document.fonts?.ready.then(() => this.resize());

    elements.start.addEventListener('click', () => this.#start({}));
    elements.stop.addEventListener('click', () => this.#send({ type: 'term-stop' }));
    elements.sessionsToggle.addEventListener('click', () => this.#setPickerOpen(!this.#pickerOpen));
    elements.sessionsClose.addEventListener('click', () => this.#setPickerOpen(false));
    elements.sessionsList.addEventListener('click', (event) => {
      const button = event.target.closest('button[data-session-id]');
      if (!button) return;
      this.#start({ sessionId: button.dataset.sessionId });
    });

    this.#syncUi();
  }

  write(data) {
    if (data) this.#hasOutput = true;
    this.#terminal.write(data);
    this.#syncUi();
  }

  focus() {
    if (this.#running) this.#terminal.focus();
  }

  setSessions(sessions) {
    this.#sessions = Array.isArray(sessions) ? sessions : [];
    this.#renderSessions();
  }

  setRunning(running, exitCode) {
    const wasRunning = this.#running;
    this.#running = running;
    const { status } = this.#elements;
    status.textContent = running ? 'Online' : exitCode != null ? `Stopped (exit ${exitCode})` : 'Offline';
    status.className = `pill ${running ? 'online' : ''}`;
    if (running) {
      this.#pickerOpen = false;
    } else if (!wasRunning && !this.#hasOutput) {
      this.#pickerOpen = true;
    }
    this.#syncUi();
  }

  #setPickerOpen(open) {
    this.#pickerOpen = open;
    this.#syncUi();
  }

  #syncUi() {
    const { start, stop, sessionsToggle, sessionsPanel, sessionsClose } = this.#elements;
    const showPicker = !this.#running && this.#pickerOpen;
    start.hidden = this.#running;
    stop.hidden = !this.#running;
    sessionsToggle.hidden = this.#running || showPicker;
    sessionsPanel.hidden = !showPicker;
    sessionsClose.hidden = !this.#hasOutput;
  }

  #renderSessions() {
    const { sessionsList } = this.#elements;
    if (!this.#sessions.length) {
      sessionsList.innerHTML = '<p class="empty">No previous sessions yet. Click <strong>＋ New</strong> to start one.</p>';
      return;
    }
    sessionsList.innerHTML = this.#sessions
      .map((s, index) => {
        const heading = s.title || s.preview || s.id.slice(0, 8);
        const subline = s.title && s.preview ? `<span class="talk-session-preview">${escapeHtml(shorten(s.preview, 90))}</span>` : '';
        const when = `${dayLabel(dayKey(s.updatedAt))} · ${timeOfDay(s.updatedAt)}`;
        const latest = index === 0 ? '<span class="pill latest">Latest</span>' : '';
        return `
          <button type="button" class="talk-session-item" data-session-id="${escapeHtml(s.id)}">
            <span class="talk-session-top">
              <strong class="talk-session-title">${escapeHtml(shorten(heading, 72))}</strong>
              ${latest}
            </span>
            ${subline}
            <span class="talk-session-meta">
              <span class="key">${escapeHtml(s.id.slice(0, 8))}</span>
              <span class="muted small">${escapeHtml(when)}</span>
            </span>
          </button>`;
      })
      .join('');
  }

  #start({ sessionId = null } = {}) {
    this.#terminal.reset();
    this.#hasOutput = false;
    this.#pickerOpen = false;
    this.#syncUi();
    this.resize();
    this.#send(sessionId ? { type: 'term-start', sessionId } : { type: 'term-start', resume: false });
    setTimeout(() => this.#terminal.focus(), 300);
  }

  resize() {
    try {
      this.#fit.fit();
      this.#send({ type: 'term-resize', cols: this.#terminal.cols, rows: this.#terminal.rows });
    } catch {
      // The panel is hidden; it will be fitted when shown again.
    }
  }
}
