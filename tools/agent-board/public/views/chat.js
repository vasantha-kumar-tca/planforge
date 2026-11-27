// #team group chat: you, the main agent's briefs, the agents' reports and their chatter.
import { avatar, dayKey, dayLabel, escapeHtml, richText, shorten, timeOfDay } from '../util.js';

const GroupWindowMs = 5 * 60_000;
const ciBot = { name: 'ci-bot', persona: { nickname: 'CI Bot', avatar: '🚦', emojiAvatar: true, color: '#475569', title: 'Build & test checks' } };
const you = {
  name: 'you',
  persona: {
    nickname: 'You (the boss)', avatar: '👑', color: '#7c3aed', title: 'Boss',
    look: { skin: '#f1c27d', hair: '#1c1917', hairStyle: 'short', accessory: 'none', pants: '#312e81' },
  },
};

export function renderChat(model, ui) {
  const messages = model.chat.filter((m) => ui.showChatter || !m.chatter);
  return `
    <section class="view chat">
      <header class="view-head">
        <div><h2># team</h2><p>Briefs, reports and everything the team says.</p></div>
        <label class="switch"><input type="checkbox" data-action="toggle-chatter" ${ui.showChatter ? 'checked' : ''}><span class="switch-track" aria-hidden="true"></span><span>Show muttering while working</span></label>
      </header>
      <div class="messages" data-scroll="chat" role="log" aria-live="polite">
        ${thread(messages, model) || `<p class="empty">No messages yet. Say hi to ${escapeHtml(model.leadName)} in the talk panel.</p>`}
      </div>
    </section>`;
}

/** Adds day dividers and groups consecutive plain messages from the same sender, Slack style. */
function thread(messages, model) {
  let html = '';
  let previous = null;
  for (const m of messages) {
    if (!previous || dayKey(previous.ts) !== dayKey(m.ts)) {
      html += `<div class="day-divider">${dayLabel(dayKey(m.ts))}</div>`;
      previous = null;
    }
    const grouped = Boolean(previous) && previous.from === m.from && !m.kind && !previous.kind
      && previous.chatter === m.chatter && m.ts - previous.ts < GroupWindowMs;
    html += message(m, model, grouped);
    previous = m;
  }
  return html;
}

function message(m, model, grouped) {
  const sender = m.from === 'you' ? you : m.from === 'ci-bot' ? ciBot : model.memberByName[m.from] ?? ciBot;
  const target = m.to ? model.memberByName[m.to] : null;
  const head = `
    <div class="msg-head">
      <strong style="color:${sender.persona.color}">${escapeHtml(sender.persona.nickname)}</strong>
      ${target ? `<span class="muted">→ @${escapeHtml(target.persona.nickname)}</span>` : ''}
      ${m.ticket ? `<span class="ticket-chip" data-action="open-ticket" data-ticket="${m.ticket.key}">${m.ticket.key}</span>` : ''}
      <span class="muted small">${timeOfDay(m.ts)}</span>
    </div>`;

  let body;
  if (m.kind === 'delegate') {
    body = `<p>📨 <strong>${escapeHtml(m.ticket?.title ?? 'New task')}</strong></p>${collapsible('Read the brief', m.text)}`;
  } else if (m.kind === 'report') {
    body = `<p>📬 Done with <strong>${escapeHtml(m.ticket?.title ?? 'the task')}</strong>: ${escapeHtml(shorten(m.text, 160))}</p>${collapsible('Full report', m.text)}`;
  } else if (m.kind === 'question') {
    body = `<p class="question">❓ ${escapeHtml(m.text)}</p>`;
  } else if (m.kind === 'check') {
    body = `<p>🚨 Build or tests failed after a change. The team is fixing it.</p>${collapsible('Details', m.text)}`;
  } else {
    body = `<div class="prose">${richText(m.text)}</div>`;
  }

  return `
    <div data-key="${m.id}" class="msg ${m.chatter ? 'chatter' : ''} ${m.from === 'you' ? 'mine' : ''} ${grouped ? 'grouped' : ''}">
      ${avatar(sender)}
      <div class="msg-main">${head}${body}</div>
    </div>`;
}

function collapsible(label, text) {
  return `<details class="inline"><summary>${label}</summary><div class="prose">${richText(text)}</div></details>`;
}
