// Ticket detail: brief, report, files and the full diff of everything the ticket changed.
import { avatar, duration, escapeHtml, formatTokens, richText, timeOfDay } from '../util.js';

export function renderTicket(ticket, model) {
  const member = model.memberByName[ticket.assignee];
  const elapsed = (ticket.endedAt ?? model.now) - (ticket.startedAt ?? ticket.createdAt);
  return `
    <div class="modal-backdrop" data-action="close-modal">
      <article class="modal" data-stop>
        <header class="modal-head" style="--c:${member?.persona.color ?? '#64748b'}">
          ${member ? avatar(member, 'lg') : ''}
          <div>
            <span class="key">${ticket.key}</span>
            <h2>${escapeHtml(ticket.title)}</h2>
            <p class="muted small">
              ${escapeHtml(member?.persona.nickname ?? ticket.assignee)} (${escapeHtml(ticket.assignee)}) ·
              created ${timeOfDay(ticket.createdAt)} · ⏱ ${duration(elapsed)} · ${ticket.toolCount} actions · ${formatTokens(ticket.tokens)} output tokens
            </p>
          </div>
          <button class="icon-button" data-action="close-modal" aria-label="Close">✕</button>
        </header>
        <div class="modal-body">
          <details open><summary>📨 Brief from ${escapeHtml(model.leadName)}</summary><div class="prose">${richText(ticket.brief || '(no brief captured)')}</div></details>
          <details ${ticket.report ? 'open' : ''}><summary>📬 Report back</summary><div class="prose">${ticket.report ? richText(ticket.report) : '<span class="muted">Not reported yet.</span>'}</div></details>
          <details ${ticket.edits.length ? 'open' : ''}><summary>🧾 Changes (${ticket.edits.length} edits in ${ticket.files.size} files)</summary>
            ${ticket.edits.map(diffBlock).join('') || '<p class="muted">No file changes.</p>'}
          </details>
        </div>
      </article>
    </div>`;
}

function diffBlock(edit) {
  const lines = edit.changes.flatMap((change) => [
    ...change.before.split('\n').filter((l, i, all) => change.before && !(i === all.length - 1 && l === '')).map((l) => `<div class="del">- ${escapeHtml(l)}</div>`),
    ...change.after.split('\n').filter((l, i, all) => change.after && !(i === all.length - 1 && l === '')).map((l) => `<div class="add">+ ${escapeHtml(l)}</div>`),
    '<div class="sep"></div>',
  ]);
  return `
    <div class="diff">
      <div class="diff-head">${edit.tool === 'Write' ? '📝 wrote' : '✏️ edited'} <code>${escapeHtml(edit.file)}</code> <span class="muted small">${timeOfDay(edit.ts)}</span></div>
      <div class="diff-body">${lines.join('')}</div>
    </div>`;
}
