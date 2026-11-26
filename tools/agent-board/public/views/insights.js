// Insights the Claude app does not show: token usage per agent, a timeline of who worked when,
// a file heatmap with "blame by agent", and the build/test check history.
import { avatar, escapeHtml, formatTokens, timeOfDay, ago } from '../util.js';

export function renderInsights(model) {
  return `
    <section class="view insights">
      <header class="view-head"><h2>📊 Insights</h2><p class="muted">From local transcripts only. Costs nothing to compute.</p></header>
      <div class="insight-grid">
        <article class="panel">${usageTable(model)}</article>
        <article class="panel">${checks(model)}</article>
        <article class="panel wide">${timeline(model)}</article>
        <article class="panel wide">${heatmap(model)}</article>
      </div>
    </section>`;
}

function usageTable(model) {
  const rows = model.members
    .map((m) => ({ m, u: model.usage[m.name] }))
    .filter(({ u }) => u && u.requests > 0)
    .sort((a, b) => b.u.output - a.u.output);
  const maxOut = Math.max(1, ...rows.map((r) => r.u.output));
  return `
    <h3>🪙 Token usage</h3>
    <table class="usage">
      <thead><tr><th>Agent</th><th>Requests</th><th>Output</th><th>Input</th><th>Cache read</th><th>Model</th></tr></thead>
      <tbody>${rows.map(({ m, u }) => `
        <tr>
          <td>${avatar(m, 'sm')} ${escapeHtml(m.persona.nickname)}</td>
          <td>${u.requests}</td>
          <td><div class="bar" style="--w:${(u.output / maxOut) * 100}%;--c:${m.persona.color}"></div>${formatTokens(u.output)}</td>
          <td>${formatTokens(u.input + u.cacheWrite)}</td>
          <td>${formatTokens(u.cacheRead)}</td>
          <td class="small muted">${escapeHtml([...u.models].join(', '))}</td>
        </tr>`).join('') || '<tr><td colspan="6" class="muted">No usage yet.</td></tr>'}
      </tbody>
    </table>
    <p class="muted small">Same usage you would see in Claude Code; the board itself uses none.</p>`;
}

function checks(model) {
  const c = model.checks;
  return `
    <h3>🚦 Build & test checks</h3>
    <div class="check-stats">
      <div><strong>${c.turnsChecked}</strong><span class="muted small">turn-end checks</span></div>
      <div><strong>${c.failures.length}</strong><span class="muted small">failures caught</span></div>
    </div>
    <ul class="check-list">${c.failures.slice(-8).reverse().map((f) => `
      <li><span class="t-err">✗</span> ${timeOfDay(f.ts)} <span class="muted small">${ago(f.ts, model.now)}</span>
        <details><summary>details</summary><pre>${escapeHtml(f.text)}</pre></details></li>`).join('') || '<li class="muted">No failures. Clean builds all round. ✨</li>'}
    </ul>`;
}

function timeline(model) {
  if (!model.range) return '<h3>🕒 Timeline</h3><p class="muted">No activity yet.</p>';
  const { from, to } = model.range;
  const span = Math.max(60_000, to - from);
  const lanes = model.members
    .filter((m) => model.timeline.has(m.name))
    .map((m) => `
      <div class="lane">
        <span class="lane-label">${m.persona.avatar} ${escapeHtml(m.persona.nickname)}</span>
        <div class="lane-track">${model.timeline.get(m.name).map((seg) => `
          <span class="seg" title="${escapeHtml(seg.label)} (${timeOfDay(seg.from)}–${timeOfDay(seg.to)})"
            style="left:${((seg.from - from) / span) * 100}%;width:max(4px,${((seg.to - seg.from) / span) * 100}%);--c:${m.persona.color}"></span>`).join('')}
        </div>
      </div>`)
    .join('');
  return `<h3>🕒 Timeline <span class="muted small">${timeOfDay(from)} → ${timeOfDay(to)}</span></h3><div class="timeline">${lanes}</div>`;
}

function heatmap(model) {
  const max = Math.max(1, ...model.files.map((f) => f.count));
  return `
    <h3>🔥 File heatmap & blame by agent</h3>
    <div class="heat">${model.files.slice(0, 40).map((f) => `
      <div class="heat-row">
        <code class="heat-file" title="${escapeHtml(f.file)}">${escapeHtml(f.file)}</code>
        <div class="heat-bar">${Object.entries(f.agents).map(([agent, n]) => {
          const m = model.memberByName[agent];
          return `<span style="width:${(n / max) * 100}%;--c:${m?.persona.color ?? '#64748b'}" title="${escapeHtml(m?.persona.nickname ?? agent)}: ${n} edits"></span>`;
        }).join('')}</div>
        <span class="small muted">${f.count}</span>
      </div>`).join('') || '<p class="muted">No files edited yet.</p>'}
    </div>`;
}
