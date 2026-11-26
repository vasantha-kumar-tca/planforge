// The Office: one desk per agent with a live status bubble.
import { avatar, escapeHtml, shorten, toolIcon, ago } from '../util.js';

const statusLabel = { working: 'Working', thinking: 'Thinking', waiting: 'Waiting for you', idle: 'Idle' };

export function renderOffice(model) {
  const desks = model.members
    .filter((m) => !m.guest || model.agents[m.name]?.last)
    .map((member) => desk(member, model))
    .join('');
  const busy = Object.values(model.agents).filter((a) => a.status === 'working' || a.status === 'thinking').length;
  return `
    <section class="view office">
      <header class="view-head">
        <h2>🏢 The Office</h2>
        <p class="muted">${busy === 0 ? 'Everyone is on a coffee break.' : `${busy} ${busy === 1 ? 'agent is' : 'agents are'} busy right now.`}</p>
      </header>
      <div class="desks">${desks}</div>
    </section>`;
}

function desk(member, model) {
  const state = model.agents[member.name];
  const bubble = state.bubble;
  const icon = bubble.icon ?? toolIcon(bubble.tool);
  const ticket = state.activeTickets[0];
  return `
    <article class="desk status-${state.status}" style="--c:${member.persona.color}" data-action="open-terminal" data-agent="${escapeHtml(member.name)}">
      <div class="bubble"><span>${icon}</span> ${escapeHtml(shorten(bubble.text, 150))}</div>
      <div class="desk-body">
        ${avatar(member, 'xl')}
        <div class="desk-info">
          <strong>${escapeHtml(member.persona.nickname)}</strong>
          <span class="muted">${escapeHtml(member.persona.title)}</span>
          <span class="pill status-pill">${statusLabel[state.status]}</span>
        </div>
      </div>
      <footer class="desk-foot">
        ${ticket ? `<span class="ticket-chip" data-action="open-ticket" data-ticket="${ticket.key}">${ticket.key} · ${escapeHtml(shorten(ticket.title, 40))}</span>` : '<span class="muted">No ticket</span>'}
        <span class="muted small">${state.last ? ago(state.last.ts, model.now) : 'not seen yet'} · ✅ ${state.doneCount}</span>
      </footer>
    </article>`;
}
