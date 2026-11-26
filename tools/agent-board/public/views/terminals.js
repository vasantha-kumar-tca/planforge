// Per-agent terminal: what each agent ran, edited, said and got back, like the Claude app shows it.
import { avatar, escapeHtml, timeOfDay, toolIcon, duration } from '../util.js';

const MaxOutputLines = 40;

export function renderTerminals(model, ui) {
  const visible = model.members.filter((m) => !m.guest || model.agents[m.name]?.last);
  const selected = ui.terminalAgent && model.memberByName[ui.terminalAgent] ? ui.terminalAgent : visible[0]?.name;
  const tabs = visible
    .map((m) => {
      const state = model.agents[m.name];
      return `<button class="term-tab ${m.name === selected ? 'active' : ''}" data-action="select-terminal" data-agent="${escapeHtml(m.name)}" style="--c:${m.persona.color}">
        ${m.persona.avatar} ${escapeHtml(m.persona.nickname)} <span class="dot status-${state.status}"></span></button>`;
    })
    .join('');
  const member = model.memberByName[selected];
  const lines = selected ? model.terminalLines(selected) : [];
  return `
    <section class="view terminals">
      <header class="view-head"><h2>🖥️ Agent Terminals</h2><p class="muted">Read-only. You talk to the team through ${escapeHtml(model.leadName)}.</p></header>
      <div class="term-tabs">${tabs}</div>
      <div class="agent-term" data-scroll="terminal">
        <div class="term-title">${member ? avatar(member, 'sm') : ''} ${escapeHtml(selected ?? '')} — ${lines.length} entries</div>
        ${lines.map(line).join('') || '<div class="t-dim">No activity yet. This agent is waiting for a ticket.</div>'}
      </div>
    </section>`;
}

function line(e) {
  const time = `<span class="t-time">${timeOfDay(e.ts)}</span>`;
  switch (e.kind) {
    case 'run-start':
      return `<div class="t-run">${time} ━━ 🎫 started: ${escapeHtml(e.title)} ━━</div>`;
    case 'run-end':
      return `<div class="t-run">${time} ━━ ✅ finished ━━</div>`;
    case 'brief':
      return `<div class="t-brief">${time} 📨 brief received <details><summary>show</summary><pre>${escapeHtml(e.text)}</pre></details></div>`;
    case 'human':
      return `<div class="t-human">${time} 👑 you: ${escapeHtml(e.text)}</div>`;
    case 'say':
      return `<div class="t-say">${time} 💬 ${escapeHtml(e.text)}</div>`;
    case 'thought':
      return `<div class="t-dim">${time} 💭 thought for ${duration(e.ms)}</div>`;
    case 'delegate':
      return `<div class="t-tool">${time} 📨 <span class="t-cmd">delegate → ${escapeHtml(e.assignee)}</span> ${escapeHtml(e.title)}${output(e.result)}</div>`;
    case 'tool':
      return `<div class="t-tool">${time} ${toolIcon(e.name)} <span class="t-name">${escapeHtml(e.name)}</span> <span class="t-cmd">${escapeHtml(e.name === 'Bash' || e.name === 'PowerShell' ? `$ ${e.summary}` : e.summary)}</span>${editPreview(e)}${output(e.result)}</div>`;
    default:
      return '';
  }
}

function editPreview(e) {
  if (!e.edit) return '';
  const added = e.edit.reduce((n, c) => n + (c.after ? c.after.split('\n').length : 0), 0);
  const removed = e.edit.reduce((n, c) => n + (c.before ? c.before.split('\n').length : 0), 0);
  return ` <span class="t-add">+${added}</span> <span class="t-del">-${removed}</span>`;
}

function output(result) {
  if (!result) return '<div class="t-dim t-pending">… running</div>';
  const lines = result.text.split('\n');
  const shown = lines.slice(0, MaxOutputLines).join('\n');
  const more = lines.length > MaxOutputLines ? `\n… ${lines.length - MaxOutputLines} more lines` : '';
  if (!result.text.trim()) return '';
  return `<pre class="t-out ${result.isError ? 't-err' : ''}">${escapeHtml(shown + more)}</pre>`;
}
