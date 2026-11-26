// Small shared helpers for the board UI.
import { characterHeadSvg } from './character.js';

export function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

/** Very small, safe markdown subset: code blocks, inline code, bold, line breaks. */
export function richText(text) {
  const parts = String(text ?? '').split(/```[a-zA-Z]*\n?/);
  return parts
    .map((part, index) => {
      const safe = escapeHtml(part);
      if (index % 2 === 1) {
        return `<pre class="code">${safe}</pre>`;
      }
      return safe
        .replace(/`([^`\n]+)`/g, '<code>$1</code>')
        .replace(/\*\*([^*\n]+)\*\*/g, '<strong>$1</strong>')
        .replace(/\n/g, '<br>');
    })
    .join('');
}

export function shorten(text, max = 140) {
  const flat = String(text ?? '').replace(/\s+/g, ' ').trim();
  return flat.length > max ? `${flat.slice(0, max - 1)}…` : flat;
}

export function timeOfDay(ts) {
  return new Date(ts).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
}

export function dayKey(ts) {
  const d = new Date(ts);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function dayLabel(key) {
  const today = dayKey(Date.now());
  const yesterday = dayKey(Date.now() - 86_400_000);
  if (key === today) return 'Today';
  if (key === yesterday) return 'Yesterday';
  return new Date(`${key}T00:00:00`).toLocaleDateString([], { weekday: 'short', day: 'numeric', month: 'short' });
}

export function duration(ms) {
  if (!Number.isFinite(ms) || ms < 0) return '—';
  const s = Math.round(ms / 1000);
  if (s < 60) return `${s}s`;
  const m = Math.round(s / 60);
  if (m < 60) return `${m}m`;
  return `${Math.floor(m / 60)}h ${m % 60}m`;
}

export function ago(ts, now = Date.now()) {
  return `${duration(now - ts)} ago`;
}

export function formatTokens(n) {
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(1)}M`;
  if (n >= 1000) return `${(n / 1000).toFixed(1)}k`;
  return String(n);
}

export function avatar(member, size = '') {
  const p = member.persona;
  const face = p.emojiAvatar ? `<span class="avatar-emoji">${p.avatar}</span>` : characterHeadSvg(p);
  return `<span class="avatar ${size}" style="--c:${p.color}" title="${escapeHtml(p.nickname)} · ${escapeHtml(member.name)}">${face}</span>`;
}

export function toolIcon(name) {
  return {
    Bash: '⌨️', PowerShell: '⌨️', Read: '📖', Edit: '✏️', MultiEdit: '✏️', Write: '📝', NotebookEdit: '📓',
    Grep: '🔎', Glob: '🗂️', WebFetch: '🌐', WebSearch: '🌐', Skill: '🎓', AskUserQuestion: '❓', Agent: '📨',
  }[name] ?? '🔧';
}
