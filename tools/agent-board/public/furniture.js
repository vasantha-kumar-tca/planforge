// Illustrated furniture for the office floor, as small inline SVG sprites in one soft, flat style
// that matches the characters. Each function returns markup; the floor positions and sizes it.

const wood = '#c8955f';
const woodDark = '#a8743f';

export const furniture = {
  sofa: (color = '#f4a6b8') => `
    <svg viewBox="0 0 64 30" aria-hidden="true">
      <ellipse cx="32" cy="28" rx="30" ry="2.4" fill="rgba(0,0,0,0.12)"/>
      <rect x="4" y="3" width="56" height="15" rx="7" fill="${shade(color, -12)}"/>
      <rect x="2" y="13" width="60" height="12" rx="5" fill="${color}"/>
      <rect x="8" y="12" width="23" height="8" rx="4" fill="${shade(color, 8)}"/>
      <rect x="33" y="12" width="23" height="8" rx="4" fill="${shade(color, 8)}"/>
      <rect x="0" y="9" width="8" height="16" rx="4" fill="${shade(color, -6)}"/>
      <rect x="56" y="9" width="8" height="16" rx="4" fill="${shade(color, -6)}"/>
      <rect x="6" y="24" width="3" height="4" rx="1" fill="${woodDark}"/><rect x="55" y="24" width="3" height="4" rx="1" fill="${woodDark}"/>
      <rect x="38" y="7" width="10" height="8" rx="3" fill="#fde68a" transform="rotate(-10 43 11)"/>
    </svg>`,

  armchair: (color = '#9ad0c2') => `
    <svg viewBox="0 0 28 26" aria-hidden="true">
      <ellipse cx="14" cy="24.5" rx="12" ry="1.8" fill="rgba(0,0,0,0.12)"/>
      <rect x="4" y="2" width="20" height="14" rx="7" fill="${shade(color, -12)}"/>
      <rect x="2" y="11" width="24" height="10" rx="4" fill="${color}"/>
      <rect x="0" y="8" width="6" height="13" rx="3" fill="${shade(color, -6)}"/><rect x="22" y="8" width="6" height="13" rx="3" fill="${shade(color, -6)}"/>
      <rect x="5" y="20" width="2.4" height="4" fill="${woodDark}"/><rect x="20.6" y="20" width="2.4" height="4" fill="${woodDark}"/>
    </svg>`,

  beanbag: (color = '#c4b5fd') => `
    <svg viewBox="0 0 26 18" aria-hidden="true">
      <ellipse cx="13" cy="16.5" rx="12" ry="1.6" fill="rgba(0,0,0,0.12)"/>
      <path d="M2 14 Q0 5 9 3 Q13 1 17 3 Q26 5 24 14 Q13 18 2 14 Z" fill="${color}"/>
      <path d="M6 10 Q13 6 20 10 Q13 13 6 10 Z" fill="${shade(color, -10)}"/>
      <ellipse cx="9" cy="5.5" rx="3" ry="1.4" fill="rgba(255,255,255,0.35)"/>
    </svg>`,

  plant: (kind = 'monstera') => {
    const pot = `<path d="M7 20 L17 20 L15.6 29 L8.4 29 Z" fill="#e8a87c"/><rect x="6" y="18.6" width="12" height="2.6" rx="1.2" fill="#d98c5f"/>`;
    const leaves = {
      monstera: `<path d="M12 19 Q4 16 3 8 Q9 8 12 15 Z" fill="#4c9a6a"/><path d="M12 19 Q20 15 22 7 Q15 7 12 15 Z" fill="#5fb07c"/>
        <path d="M12 19 Q10 9 13 2 Q17 8 12 19 Z" fill="#3f8a5d"/><path d="M8 11 L10 13 M16 10 L14 13" stroke="#e8f5e9" stroke-width="0.6"/>`,
      round: `<circle cx="12" cy="11" r="8" fill="#6bb88a"/><circle cx="8" cy="9" r="3" fill="#7fca9c"/><circle cx="15" cy="13" r="3.4" fill="#58a577"/>`,
      tall: `<path d="M12 19 Q9 10 11 0 Q14 9 12 19 Z" fill="#4c9a6a"/><path d="M12 19 Q4 12 5 4 Q10 10 12 19 Z" fill="#5fb07c"/><path d="M12 19 Q20 12 19 4 Q14 10 12 19 Z" fill="#3f8a5d"/>`,
      cactus: `<rect x="9.5" y="5" width="5" height="15" rx="2.5" fill="#5fb07c"/><rect x="5" y="9" width="4" height="7" rx="2" fill="#5fb07c"/><rect x="15" y="7" width="4" height="7" rx="2" fill="#5fb07c"/><circle cx="12" cy="5" r="1.4" fill="#f9a8d4"/>`,
    }[kind];
    return `<svg viewBox="0 0 24 30" aria-hidden="true"><ellipse cx="12" cy="29" rx="7" ry="1.2" fill="rgba(0,0,0,0.12)"/>${leaves}${pot}</svg>`;
  },

  floorLamp: (shadeColor = '#ffe8b0') => `
    <svg viewBox="0 0 18 44" aria-hidden="true">
      <ellipse cx="9" cy="43" rx="6" ry="1.2" fill="rgba(0,0,0,0.15)"/>
      <rect x="8.2" y="12" width="1.6" height="30" fill="#6b5b4b"/>
      <ellipse cx="9" cy="42" rx="5" ry="1.4" fill="#6b5b4b"/>
      <path class="lamp-shade" d="M2 13 L5 2 L13 2 L16 13 Z" fill="${shadeColor}" stroke="#d9b86c" stroke-width="0.6"/>
      <ellipse class="lamp-bulb" cx="9" cy="13" rx="5.5" ry="1.2" fill="#fff6d5"/>
    </svg>`,

  deskLamp: () => `
    <svg viewBox="0 0 16 18" aria-hidden="true">
      <ellipse cx="5" cy="17" rx="4" ry="1" fill="#475569"/>
      <path d="M5 17 L5 10 L11 5" stroke="#475569" stroke-width="1.3" fill="none" stroke-linecap="round"/>
      <path class="lamp-shade" d="M8 3 L14 1 L16 7 Z" fill="#fca5a5"/>
      <circle class="lamp-bulb" cx="13.8" cy="6.2" r="1.3" fill="#fff6d5"/>
    </svg>`,

  pendant: () => `
    <svg viewBox="0 0 14 22" aria-hidden="true">
      <line x1="7" y1="0" x2="7" y2="12" stroke="#6b5b4b" stroke-width="0.7"/>
      <path class="lamp-shade" d="M1 20 Q1 12 7 12 Q13 12 13 20 Z" fill="#f6c177"/>
      <ellipse class="lamp-bulb" cx="7" cy="20" rx="6" ry="1.2" fill="#fff6d5"/>
    </svg>`,

  bookshelf: () => {
    const books = ['#f87171', '#60a5fa', '#fbbf24', '#34d399', '#a78bfa', '#f472b6', '#fb923c', '#38bdf8'];
    const row = (y, offset) => books.slice(offset, offset + 5).map((c, i) => `<rect x="${4 + i * 4.6}" y="${y + (i % 2)}" width="3.6" height="${9 - (i % 2)}" rx="0.6" fill="${c}"/>`).join('');
    return `
      <svg viewBox="0 0 32 36" aria-hidden="true">
        <ellipse cx="16" cy="35" rx="15" ry="1.2" fill="rgba(0,0,0,0.12)"/>
        <rect x="1" y="1" width="30" height="33" rx="2" fill="${wood}"/>
        <rect x="3" y="3" width="26" height="9.5" fill="#8a5a2b"/><rect x="3" y="14.5" width="26" height="9.5" fill="#8a5a2b"/><rect x="3" y="26" width="26" height="6" fill="#8a5a2b"/>
        ${row(3.5, 0)}${row(15, 3)}
        <circle cx="10" cy="29" r="2.4" fill="#6bb88a"/><rect x="18" y="27.5" width="8" height="4" rx="1" fill="#fde68a"/>
      </svg>`;
  },

  coffeeBar: () => `
    <svg viewBox="0 0 40 26" aria-hidden="true">
      <ellipse cx="20" cy="25" rx="19" ry="1.2" fill="rgba(0,0,0,0.12)"/>
      <rect x="1" y="12" width="38" height="12" rx="2" fill="${wood}"/><rect x="1" y="11" width="38" height="3" rx="1.5" fill="#e7d2b5"/>
      <rect x="5" y="2" width="11" height="10" rx="2" fill="#475569"/><rect x="7" y="4" width="7" height="3" rx="1" fill="#94a3b8"/>
      <circle cx="10.5" cy="9" r="1" fill="#f87171"/>
      <rect x="20" y="7" width="4" height="4" rx="1" fill="#fff"/><rect x="26" y="7" width="4" height="4" rx="1" fill="#fde68a"/>
      <path d="M22 5 Q23 3 22 1.5 M28 5 Q29 3 28 1.5" stroke="#cbd5e1" stroke-width="0.6" fill="none" class="steam"/>
      <circle cx="34" cy="8" r="3" fill="#fbcfe8"/>
    </svg>`,

  waterCooler: () => `
    <svg viewBox="0 0 14 30" aria-hidden="true">
      <ellipse cx="7" cy="29" rx="6" ry="1" fill="rgba(0,0,0,0.12)"/>
      <rect x="2" y="13" width="10" height="16" rx="2" fill="#e2e8f0"/><rect x="5" y="17" width="4" height="2" rx="1" fill="#60a5fa"/>
      <path d="M3 13 Q3 2 7 1 Q11 2 11 13 Z" fill="#bae6fd" opacity="0.85"/>
    </svg>`,

  roundTable: () => `
    <svg viewBox="0 0 26 18" aria-hidden="true">
      <ellipse cx="13" cy="17" rx="10" ry="1.2" fill="rgba(0,0,0,0.12)"/>
      <rect x="11.6" y="7" width="2.8" height="9" fill="${woodDark}"/>
      <ellipse cx="13" cy="7" rx="12" ry="5" fill="${wood}"/><ellipse cx="13" cy="6.4" rx="11" ry="4.2" fill="#dcb07c"/>
      <rect x="7" y="3.4" width="3" height="3" rx="1" fill="#fff"/><circle cx="17" cy="5.6" r="1.8" fill="#fca5a5"/>
    </svg>`,

  tvConsole: () => `
    <svg viewBox="0 0 34 26" aria-hidden="true">
      <ellipse cx="17" cy="25" rx="16" ry="1" fill="rgba(0,0,0,0.12)"/>
      <rect x="3" y="0.5" width="28" height="16" rx="2" fill="#334155"/><rect class="tv-screen" x="5" y="2.5" width="24" height="12" rx="1" fill="#7dd3fc"/>
      <rect x="1" y="17" width="32" height="7" rx="2" fill="${wood}"/><rect x="13" y="19" width="8" height="3" rx="1.5" fill="#a78bfa"/>
    </svg>`,

  cabinet: () => `
    <svg viewBox="0 0 16 22" aria-hidden="true">
      <rect x="1" y="1" width="14" height="20" rx="1.5" fill="#cbd5e1"/>
      <rect x="2.5" y="3" width="11" height="5" rx="1" fill="#e2e8f0"/><rect x="2.5" y="9.5" width="11" height="5" rx="1" fill="#e2e8f0"/><rect x="2.5" y="16" width="11" height="4" rx="1" fill="#e2e8f0"/>
      <rect x="6.5" y="5" width="3" height="1" fill="#64748b"/><rect x="6.5" y="11.5" width="3" height="1" fill="#64748b"/>
    </svg>`,

  catBowl: () => `
    <svg viewBox="0 0 20 10" aria-hidden="true">
      <ellipse cx="10" cy="9" rx="9" ry="1" fill="rgba(0,0,0,0.12)"/>
      <path d="M2 4 L18 4 L16 9 L4 9 Z" fill="#7dd3fc" stroke="#3d2b3f" stroke-width="0.8" stroke-linejoin="round"/>
      <ellipse cx="10" cy="4" rx="8" ry="1.6" fill="#c08457"/><circle cx="7" cy="3.6" r="1" fill="#a16207"/><circle cx="12" cy="3.4" r="1" fill="#a16207"/>
      <text x="10" y="8" font-size="3" text-anchor="middle" fill="#fff" font-weight="800">CAT</text>
    </svg>`,

  clock: () => `
    <svg viewBox="0 0 14 14" aria-hidden="true">
      <circle cx="7" cy="7" r="6.4" fill="#fff" stroke="#f9a8d4" stroke-width="1.2"/>
      <path class="clock-hand" d="M7 7 L7 3" stroke="#3a2e4a" stroke-width="0.9" stroke-linecap="round"/>
      <path d="M7 7 L9.6 8.2" stroke="#3a2e4a" stroke-width="0.9" stroke-linecap="round"/>
    </svg>`,

  frame: (sky = '#bfdbfe') => `
    <svg viewBox="0 0 18 14" aria-hidden="true">
      <rect x="0.5" y="0.5" width="17" height="13" rx="1" fill="#fff" stroke="${wood}" stroke-width="1"/>
      <rect x="2" y="2" width="14" height="10" fill="${sky}"/><path d="M2 12 L7 6 L10 9 L12 7 L16 12 Z" fill="#86efac"/><circle cx="13" cy="4.4" r="1.4" fill="#fde68a"/>
    </svg>`,
};

/** Lightens (positive) or darkens (negative) a #rrggbb colour by a percentage. */
function shade(hex, percent) {
  const n = parseInt(hex.slice(1), 16);
  const adjust = (c) => Math.max(0, Math.min(255, Math.round(c + (percent / 100) * (percent > 0 ? 255 - c : c))));
  const r = adjust((n >> 16) & 255);
  const g = adjust((n >> 8) & 255);
  const b = adjust(n & 255);
  return `#${((1 << 24) | (r << 16) | (g << 8) | b).toString(16).slice(1)}`;
}
