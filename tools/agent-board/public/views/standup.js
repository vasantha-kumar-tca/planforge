// Daily standup, generated from what each agent actually did (no AI, no tokens).
import { avatar, dayLabel, escapeHtml } from '../util.js';

export function renderStandup(model, ui) {
  const day = model.standupDays.find((d) => d.key === ui.standupDay) ?? model.standupDays[0];
  const picker = model.standupDays
    .map((d) => `<button class="chip ${d.key === day.key ? 'active' : ''}" data-action="standup-day" data-day="${d.key}">${dayLabel(d.key)}</button>`)
    .join('');
  const present = day.entries.filter((e) => e.active || e.doing.length || e.done.length || e.blockers.length);
  const absent = day.entries.filter((e) => !present.includes(e) && !e.member.guest);
  return `
    <section class="view standup">
      <header class="view-head">
        <h2>☕ Daily Standup</h2>
        <div class="chips">${picker}</div>
      </header>
      <div class="standup-grid">
        ${present.map((e) => card(e, model)).join('') || '<p class="empty">Nobody has worked on this day yet.</p>'}
      </div>
      ${absent.length ? `<p class="muted small">Day off: ${absent.map((e) => `${e.member.persona.avatar} ${escapeHtml(e.member.persona.nickname)}`).join(', ')}</p>` : ''}
    </section>`;
}

function card(entry, model) {
  const p = entry.member.persona;
  const isMain = entry.member.name === model.mainAgent;
  const list = (items, empty) => (items.length ? `<ul>${items.map((i) => `<li>${i}</li>`).join('')}</ul>` : `<p class="muted small">${empty}</p>`);
  const ticketLink = (t) => `<span class="ticket-chip" data-action="open-ticket" data-ticket="${t.key}">${t.key}</span> ${escapeHtml(t.title)}`;
  return `
    <article class="standup-card" style="--c:${p.color}">
      <header>${avatar(entry.member, 'lg')}<div><strong>${escapeHtml(p.nickname)}</strong><p class="muted small">"${escapeHtml(p.standupIntro)}"</p></div></header>
      <h4>✅ Done</h4>
      ${list(isMain ? entry.delegated.map((t) => `Handed out ${ticketLink(t)}`) : entry.done.map(ticketLink), isMain ? 'Kept the team organised.' : 'Nothing finished yet.')}
      <h4>🔨 Doing</h4>
      ${list(entry.doing.map(ticketLink), 'Free for new work.')}
      <h4>🚧 Blockers</h4>
      ${list(entry.blockers.map(escapeHtml), 'None! 🎉')}
    </article>`;
}
