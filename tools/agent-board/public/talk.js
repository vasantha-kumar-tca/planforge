// "Talk to the main agent" panel: a real Claude Code terminal (xterm.js) plus a friendly
// message box that pastes your text into it.
export class TalkPanel {
  #terminal;
  #fit;
  #send;
  #elements;
  #leadName = 'the main agent';
  #running = false;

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
    new ResizeObserver(() => this.#resize()).observe(elements.terminal);

    elements.start.addEventListener('click', () => this.#start(false));
    elements.resume.addEventListener('click', () => this.#start(true));
    elements.stop.addEventListener('click', () => this.#send({ type: 'term-stop' }));
    elements.form.addEventListener('submit', (event) => {
      event.preventDefault();
      const text = elements.input.value.trim();
      if (!text) return;
      this.#send({ type: 'chat', text });
      elements.input.value = '';
      this.#terminal.focus();
    });
    elements.input.addEventListener('keydown', (event) => {
      if (event.key === 'Enter' && !event.shiftKey) {
        event.preventDefault();
        elements.form.requestSubmit();
      }
    });
  }

  write(data) {
    this.#terminal.write(data);
  }

  /** The name used in the message box prompt, e.g. "Sam". */
  setLead(name) {
    this.#leadName = name;
    this.#updatePlaceholder();
  }

  setRunning(running, exitCode) {
    this.#running = running;
    const { status, start, resume, stop, input, send } = this.#elements;
    status.textContent = running ? 'Online' : exitCode != null ? `Stopped (exit ${exitCode})` : 'Offline';
    status.className = `pill ${running ? 'online' : ''}`;
    start.hidden = running;
    resume.hidden = running;
    stop.hidden = !running;
    input.disabled = !running;
    send.disabled = !running;
    this.#updatePlaceholder();
  }

  #updatePlaceholder() {
    this.#elements.input.placeholder = this.#running
      ? `Message ${this.#leadName}… (Enter to send, Shift+Enter for a new line)`
      : `Start or resume ${this.#leadName} to chat`;
  }

  #start(resume) {
    this.#terminal.reset();
    this.#resize();
    this.#send({ type: 'term-start', resume });
    setTimeout(() => this.#terminal.focus(), 300);
  }

  #resize() {
    try {
      this.#fit.fit();
      this.#send({ type: 'term-resize', cols: this.#terminal.cols, rows: this.#terminal.rows });
    } catch {
      // The panel is hidden; it will be fitted when shown again.
    }
  }
}
