// Team profiles: role, model, skills and a few stats per agent.
import { avatar, escapeHtml, formatTokens } from '../util.js';

export function renderTeam(model) {
  return `
    <section class="view team">
      <header class="view-head">
        <h2>👥 The Team</h2>
        <p class="muted">Profiles come from <code>.claude/agents/*.md</code>. Skills are the ones each agent owns.</p>
      </header>
      <div class="profiles">${model.members.filter((m) => !m.guest).map((m) => profile(m, model)).join('')}</div>
    </section>`;
}

function profile(member, model) {
  const usage = model.usage[member.name];
  const files = model.files.filter((f) => f.agents[member.name]).length;
  return `
    <article class="profile" style="--c:${member.persona.color}">
      <header>${avatar(member, 'xl')}
        <div>
          <h3>${escapeHtml(member.persona.nickname)} <span class="muted small">${escapeHtml(member.name)}</span></h3>
          <p class="muted">${escapeHtml(member.persona.title)}${member.model ? ` · <span class="pill">${escapeHtml(member.model)}</span>` : ''}</p>
        </div>
      </header>
      <p class="small">${escapeHtml(member.description ?? '')}</p>
      <div class="skills">${member.skills.map((s) => `<span class="skill">🎓 ${escapeHtml(s)}</span>`).join('') || '<span class="muted small">No skills</span>'}</div>
      <footer class="stats small">
        <span>✅ ${model.agents[member.name]?.doneCount ?? 0} tickets</span>
        <span>📄 ${files} files</span>
        <span>🪙 ${formatTokens(usage?.output ?? 0)} tokens out</span>
      </footer>
    </article>`;
}
