// Jira-style board: one ticket per delegation from the main agent.
import { avatar, duration, escapeHtml, shorten } from '../util.js';

const columns = [
  { id: 'todo', title: '📋 To Do' },
  { id: 'progress', title: '🔨 In Progress' },
  { id: 'review', title: '🔍 In Review' },
  { id: 'attention', title: '🚩 Needs Attention' },
  { id: 'done', title: '✅ Done' },
];

export function renderBoard(model) {
  const lanes = columns.map((column) => {
    const tickets = model.tickets.filter((t) => t.status === column.id).sort((a, b) => b.createdAt - a.createdAt);
    return `
      <div class="column">
        <h3>${column.title} <span class="count">${tickets.length}</span></h3>
        ${tickets.map((t) => card(t, model)).join('') || '<p class="empty">Nothing here</p>'}
      </div>`;
  });
  return `
    <section class="view board">
      <header class="view-head">
        <h2>🗂️ Sprint Board</h2>
        <p class="muted">Each delegation from ${escapeHtml(model.leadName)} is a ticket. Click one for the brief, the report and the diff.</p>
      </header>
      <div class="columns">${lanes.join('')}</div>
    </section>`;
}

function card(ticket, model) {
  const member = model.memberByName[ticket.assignee];
  const elapsed = (ticket.endedAt ?? (ticket.startedAt ? model.now : null)) - (ticket.startedAt ?? ticket.createdAt);
  return `
    <article class="card" data-key="${ticket.key}" data-action="open-ticket" data-ticket="${ticket.key}" style="--c:${member?.persona.color ?? '#64748b'}">
      <div class="card-top"><span class="key">${ticket.key}</span>${member ? avatar(member, 'sm') : ''}</div>
      <p class="card-title">${escapeHtml(shorten(ticket.title, 90))}</p>
      <div class="card-meta muted small">
        <span>${escapeHtml(member?.persona.nickname ?? ticket.assignee)}</span>
        <span>⏱ ${duration(elapsed)}</span>
        ${ticket.files.size ? `<span>📄 ${ticket.files.size}</span>` : ''}
      </div>
    </article>`;
}
