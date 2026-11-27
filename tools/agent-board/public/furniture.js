// 3D isometric illustrated furniture for the office floor, drawn as crisp inline SVG sprites
// aligned to the 2:1 isometric grid (+u down-right, +v down-left) with consistent top-left
// key lighting, shaded side planes, soft floor shadows, and rounded cosy bevels.

const woodTop = '#edd0a6';
const woodLeft = '#d4a26a';
const woodRight = '#b37d47';
const woodDark = '#8d5d30';

/** Builds a 3D isometric box from its top-north corner (x, y) with lengths along +u (lu), +v (lv) and vertical height h. */
function isoBox(x, y, lu, lv, h, { top, left, right, stroke = 'rgba(61,43,63,0.16)' }) {
  const ux = lu, uy = lu * 0.5;
  const vx = -lv, vy = lv * 0.5;
  // Top face vertices: N, E, S, W
  const nx = x, ny = y;
  const ex = x + ux, ey = y + uy;
  const sx = x + ux + vx, sy = y + uy + vy;
  const wx = x + vx, wy = y + vy;
  const s = `stroke="${stroke}" stroke-width="0.45" stroke-linejoin="round"`;
  return `
    <polygon points="${wx},${wy} ${sx},${sy} ${sx},${sy + h} ${wx},${wy + h}" fill="${left}" ${s}/>
    <polygon points="${sx},${sy} ${ex},${ey} ${ex},${ey + h} ${sx},${sy + h}" fill="${right}" ${s}/>
    <polygon points="${nx},${ny} ${ex},${ey} ${sx},${sy} ${wx},${wy}" fill="${top}" ${s}/>`;
}

export const furniture = {
  /** 3D isometric cushioned sofa aligned along the +u axis, facing SW (+v). */
  sofa: (color = '#f4a6b8') => {
    const top = shade(color, 18);
    const front = color;
    const side = shade(color, -22);
    const back = shade(color, -10);
    return `
      <svg viewBox="0 0 88 58" aria-hidden="true">
        <polygon points="8,36 48,16 84,34 44,54" fill="rgba(50,28,70,0.16)"/>
        <!-- Wooden legs -->
        <rect x="13" y="34" width="2.8" height="6" rx="1" fill="${woodDark}"/>
        <rect x="44" y="48" width="2.8" height="6" rx="1" fill="${woodDark}"/>
        <rect x="75" y="33" width="2.8" height="6" rx="1" fill="${woodDark}"/>
        <!-- Backrest -->
        ${isoBox(44, 6, 36, 9, 17, { top: shade(color, 8), left: back, right: side })}
        <!-- Seat base -->
        ${isoBox(35, 19, 36, 15, 9, { top: front, left: shade(color, -8), right: side })}
        <!-- Two plush seat cushions -->
        ${isoBox(34, 16.5, 17, 13.5, 4.5, { top: top, left: front, right: shade(color, -14) })}
        ${isoBox(51.5, 25.2, 17, 13.5, 4.5, { top: top, left: front, right: shade(color, -14) })}
        <!-- Left & right armrests -->
        ${isoBox(34, 11, 7, 19, 15, { top: top, left: front, right: side })}
        ${isoBox(69, 28.5, 7, 19, 15, { top: top, left: front, right: side })}
        <!-- Cosy throw pillow -->
        <polygon points="56,17 65,21.5 62,28 53,23.5" fill="#fde68a" stroke="rgba(161,98,7,0.3)" stroke-width="0.5"/>
        <polygon points="56,17 53,23.5 50.5,21.5 53.5,15.5" fill="#fcd34d"/>
      </svg>`;
  },

  /** 3D isometric armchair with angled backrest and cushioned seat. */
  armchair: (color = '#9ad0c2') => {
    const top = shade(color, 18);
    const side = shade(color, -22);
    return `
      <svg viewBox="0 0 46 42" aria-hidden="true">
        <ellipse cx="23" cy="36" rx="17" ry="6" fill="rgba(50,28,70,0.16)"/>
        <rect x="11" y="29" width="2.4" height="5" rx="0.8" fill="${woodDark}"/>
        <rect x="23" y="34" width="2.4" height="5" rx="0.8" fill="${woodDark}"/>
        <rect x="34" y="28" width="2.4" height="5" rx="0.8" fill="${woodDark}"/>
        <!-- Backrest -->
        ${isoBox(24, 5, 16, 6, 15, { top: shade(color, 10), left: color, right: side })}
        <!-- Seat cushion -->
        ${isoBox(18, 16, 16, 13, 8, { top: top, left: color, right: side })}
        <!-- Armrests -->
        ${isoBox(18, 12, 4.5, 14, 11, { top: top, left: color, right: side })}
        ${isoBox(31, 18.5, 4.5, 14, 11, { top: top, left: color, right: side })}
      </svg>`;
  },

  /** 3D sculpted puffy beanbag with soft dimple and specular highlight. */
  beanbag: (color = '#c4b5fd') => `
    <svg viewBox="0 0 36 28" aria-hidden="true">
      <ellipse cx="18" cy="23.5" rx="15" ry="4.5" fill="rgba(50,28,70,0.18)"/>
      <path d="M4 18.5 C2 10 9 4 18 4 C27 4 34 10 32 18.5 C30 24.5 24 25.5 18 25.5 C12 25.5 6 24.5 4 18.5 Z" fill="${color}" stroke="${shade(color, -32)}" stroke-opacity="0.35" stroke-width="0.6"/>
      <path d="M5 18.5 C7 24 14 25.5 19 25.5 C26 25.5 31 23 32 17 C29 21 23 22 16 21.5 C10 21 6.5 19.5 5 18.5 Z" fill="${shade(color, -24)}" opacity="0.55"/>
      <ellipse cx="18" cy="12.5" rx="9" ry="4.5" fill="${shade(color, -12)}" opacity="0.6"/>
      <ellipse cx="13" cy="8.5" rx="4.5" ry="2.1" fill="#fff" opacity="0.38" transform="rotate(-14 13 8.5)"/>
    </svg>`,

  /** 3D potted plant with isometric rim, soil ellipse, and layered foliage. */
  plant: (kind = 'monstera') => {
    const pot = `
      <path d="M7.5 22 L18.5 22 L16.8 32.5 Q13 34.4 9.2 32.5 Z" fill="#df9364"/>
      <path d="M13 22 L18.5 22 L16.8 32.5 Q15 33.4 13 33.4 Z" fill="#c27446" opacity="0.55"/>
      <ellipse cx="13" cy="22" rx="6.2" ry="2.7" fill="#e9a87c"/>
      <ellipse cx="13" cy="21.8" rx="4.8" ry="1.9" fill="#6b442a"/>`;
    const leaves = {
      monstera: `
        <path d="M13 21 Q3 17 2 8 Q9 7 13 16 Z" fill="#3e8e5c"/>
        <path d="M13 21 Q23 16 24 7 Q16 7 13 16 Z" fill="#52a872"/>
        <path d="M13 21 Q10 10 13 2 Q18 8 13 21 Z" fill="#68be86"/>
        <path d="M8 11 L10.5 13.5 M17 10.5 L14.5 13.5" stroke="#d9f9e5" stroke-width="0.7" stroke-linecap="round"/>`,
      round: `
        <circle cx="13" cy="12.5" r="8.2" fill="#4fa672"/>
        <circle cx="9.6" cy="10" r="4.2" fill="#77cc98" opacity="0.8"/>
        <circle cx="16.5" cy="14" r="3.8" fill="#3a8658" opacity="0.7"/>`,
      tall: `
        <path d="M13 21 Q9 10 12 0.5 Q16 9 13 21 Z" fill="#469966"/>
        <path d="M13 21 Q4 13 5 4 Q10 10 13 21 Z" fill="#67bd86"/>
        <path d="M13 21 Q22 13 21 4 Q15 10 13 21 Z" fill="#367d52"/>`,
      cactus: `
        <rect x="10.2" y="5.5" width="5.6" height="16" rx="2.8" fill="#57ad78"/>
        <rect x="13" y="5.5" width="2.8" height="16" rx="1.4" fill="#3e8a5c" opacity="0.45"/>
        <rect x="5.4" y="10" width="4.2" height="7.4" rx="2.1" fill="#68be86"/>
        <rect x="16.4" y="8" width="4.2" height="7.4" rx="2.1" fill="#459464"/>
        <circle cx="13" cy="5.2" r="1.7" fill="#f9a8d4"/>`,
    }[kind];
    return `<svg viewBox="0 0 26 36" aria-hidden="true"><ellipse cx="13" cy="33" rx="8" ry="3" fill="rgba(50,28,70,0.16)"/>${pot}${leaves}</svg>`;
  },

  /** 3D floor lamp with circular weighted base, brass stem, and glowing conical shade. */
  floorLamp: (shadeColor = '#ffe8b0') => `
    <svg viewBox="0 0 24 52" aria-hidden="true">
      <ellipse cx="12" cy="48" rx="8" ry="3" fill="rgba(50,28,70,0.18)"/>
      <ellipse cx="12" cy="47" rx="6.2" ry="2.4" fill="#5a4b3d"/>
      <ellipse cx="12" cy="46.2" rx="5.5" ry="2" fill="#826f5d"/>
      <rect x="11" y="15" width="2" height="31" fill="#6b5b4b"/>
      <rect x="11" y="15" width="0.7" height="31" fill="#a89480" opacity="0.6"/>
      <path class="lamp-shade" d="M4 16 L7.5 3.5 Q12 1.5 16.5 3.5 L20 16 Q12 19 4 16 Z" fill="${shadeColor}" stroke="#d9b86c" stroke-width="0.6"/>
      <path d="M12 2.6 L16.5 3.5 L20 16 Q16 17.5 12 17.5 Z" fill="#c99b42" opacity="0.18"/>
      <ellipse class="lamp-bulb" cx="12" cy="16.2" rx="6.8" ry="2.1" fill="#fff6d5"/>
    </svg>`,

  /** 3D articulated desk lamp for workstations. */
  deskLamp: () => `
    <svg viewBox="0 0 20 22" aria-hidden="true">
      <ellipse cx="7" cy="19.5" rx="5" ry="2" fill="#334155"/>
      <ellipse cx="7" cy="18.8" rx="4.4" ry="1.6" fill="#64748b"/>
      <path d="M7 18.8 L6.2 11 L13 5.5" stroke="#475569" stroke-width="1.5" fill="none" stroke-linecap="round" stroke-linejoin="round"/>
      <path class="lamp-shade" d="M9.5 3.5 L16 1.5 L18.5 8.5 Q13.5 9 9.5 3.5 Z" fill="#fb9292" stroke="#b91c1c" stroke-opacity="0.25" stroke-width="0.5"/>
      <circle class="lamp-bulb" cx="15.5" cy="7.5" r="1.6" fill="#fff6d5"/>
    </svg>`,

  /** 3D dome ceiling pendant lamp. */
  pendant: () => `
    <svg viewBox="0 0 18 26" aria-hidden="true">
      <line x1="9" y1="0" x2="9" y2="12" stroke="#6b5b4b" stroke-width="0.9"/>
      <path class="lamp-shade" d="M2 21 Q2 12 9 12 Q16 12 16 21 Z" fill="#f6c177" stroke="#c88a3c" stroke-width="0.5"/>
      <path d="M9 12 Q16 12 16 21 L9 21 Z" fill="#c88a3c" opacity="0.22"/>
      <ellipse class="lamp-bulb" cx="9" cy="21" rx="6.8" ry="2" fill="#fff6d5"/>
    </svg>`,

  /** 3D isometric bookcase with recessed shelves and colorful angled book spines. */
  bookshelf: () => `
    <svg viewBox="0 0 46 54" aria-hidden="true">
      <polygon points="6,41 24,32 42,41 24,50" fill="rgba(50,28,70,0.16)"/>
      <!-- Main 3D cabinet shell -->
      ${isoBox(24, 3, 18, 12, 36, { top: woodTop, left: woodLeft, right: woodRight })}
      <!-- Recessed shelves on front-left face -->
      <polygon points="14,12 28.5,19.2 28.5,27 14,19.8" fill="#7c4e24"/>
      <polygon points="14,22 28.5,29.2 28.5,37 14,29.8" fill="#7c4e24"/>
      <polygon points="14,32 28.5,39.2 28.5,45.5 14,38.3" fill="#7c4e24"/>
      <!-- Books row 1 -->
      <polygon points="15,13 17.6,14.3 17.6,20.8 15,19.5" fill="#f87171"/>
      <polygon points="18,14.5 20.4,15.7 20.4,22.2 18,21" fill="#60a5fa"/>
      <polygon points="20.8,16.4 23.4,17.7 23.4,23.7 20.8,22.4" fill="#fbbf24"/>
      <polygon points="23.8,17.4 26.2,18.6 26.2,25.1 23.8,23.9" fill="#34d399"/>
      <!-- Books row 2 -->
      <polygon points="15,23.5 17.6,24.8 17.6,31 15,29.7" fill="#a78bfa"/>
      <polygon points="18,24.5 20.8,25.9 20.8,32.5 18,31.1" fill="#f472b6"/>
      <polygon points="21.2,26.6 23.8,27.9 23.8,34 21.2,32.7" fill="#fb923c"/>
      <polygon points="24.2,27.6 26.8,28.9 26.8,35.4 24.2,34.1" fill="#38bdf8"/>
      <!-- Bottom shelf plant & box -->
      <circle cx="18" cy="36.5" r="2.2" fill="#68be86"/>
      <polygon points="22,36.5 27,39 27,43.5 22,41" fill="#fde68a"/>
    </svg>`,

  /** 3D isometric coffee bar counter with espresso machine, mugs, and pastry dome. */
  coffeeBar: () => `
    <svg viewBox="0 0 64 46" aria-hidden="true">
      <polygon points="6,31 32,18 60,32 34,45" fill="rgba(50,28,70,0.16)"/>
      <!-- Counter base -->
      ${isoBox(32, 14, 26, 13, 16, { top: '#f5eadb', left: woodLeft, right: woodRight })}
      <!-- 3D Espresso machine -->
      ${isoBox(27, 4, 9, 7, 10, { top: '#94a3b8', left: '#475569', right: '#334155' })}
      <circle cx="24" cy="14" r="1.2" fill="#f87171"/>
      <!-- Mugs & steam -->
      <rect x="33" y="15.5" width="3.8" height="4.2" rx="1" fill="#fff" stroke="#cbd5e1" stroke-width="0.4"/>
      <rect x="39" y="18.2" width="3.8" height="4.2" rx="1" fill="#fde68a" stroke="#eab308" stroke-width="0.4"/>
      <path d="M35 14 Q36 11.5 35 9.5 M41 16.5 Q42 14 41 12" stroke="#cbd5e1" stroke-width="0.8" fill="none" class="steam"/>
      <!-- Pastry dome -->
      <ellipse cx="47.5" cy="24.5" rx="4.2" ry="2.2" fill="#f472b6" opacity="0.7"/>
      <path d="M43.5 24.5 Q47.5 18 51.5 24.5 Z" fill="rgba(255,255,255,0.55)" stroke="#f9a8d4" stroke-width="0.5"/>
    </svg>`,

  /** 3D isometric water cooler dispenser with translucent cylindrical jug. */
  waterCooler: () => `
    <svg viewBox="0 0 26 42" aria-hidden="true">
      <ellipse cx="13" cy="38" rx="8" ry="3" fill="rgba(50,28,70,0.16)"/>
      ${isoBox(13, 15, 7.5, 7.5, 19, { top: '#f8fafc', left: '#e2e8f0', right: '#cbd5e1' })}
      <polygon points="8,24 12,26 12,29 8,27" fill="#60a5fa"/>
      <!-- Water jug -->
      <path d="M7.5 16 L7.5 6.5 Q13 3 18.5 6.5 L18.5 16 Q13 18.5 7.5 16 Z" fill="#bae6fd" opacity="0.88" stroke="#7dd3fc" stroke-width="0.5"/>
      <ellipse cx="13" cy="9" rx="5.2" ry="2" fill="#7dd3fc" opacity="0.65"/>
      <ellipse cx="13" cy="6.2" rx="4.6" ry="1.8" fill="#e0f2fe"/>
    </svg>`,

  /** 3D isometric pedestal coffee table with beveled top and mug. */
  roundTable: () => `
    <svg viewBox="0 0 42 30" aria-hidden="true">
      <ellipse cx="21" cy="25.5" rx="14" ry="4.5" fill="rgba(50,28,70,0.16)"/>
      <ellipse cx="21" cy="24.5" rx="8" ry="3" fill="${woodDark}"/>
      <rect x="19" y="13" width="4" height="11.5" fill="${woodRight}"/>
      <ellipse cx="21" cy="13.5" rx="16.5" ry="7.4" fill="${woodRight}"/>
      <ellipse cx="21" cy="11.6" rx="16.5" ry="7.2" fill="${woodTop}" stroke="${woodLeft}" stroke-width="0.6"/>
      <rect x="13" y="8" width="3.5" height="3.8" rx="1" fill="#fff" stroke="#cbd5e1" stroke-width="0.4"/>
      <ellipse cx="27" cy="12" rx="2.8" ry="1.4" fill="#fca5a5"/>
    </svg>`,

  /** 3D isometric media console and angled flatscreen TV. */
  tvConsole: () => `
    <svg viewBox="0 0 58 46" aria-hidden="true">
      <polygon points="6,32 30,20 54,32 30,44" fill="rgba(50,28,70,0.16)"/>
      ${isoBox(30, 19, 22, 10, 11, { top: woodTop, left: woodLeft, right: woodRight })}
      <!-- TV stand & 3D angled screen -->
      <rect x="28" y="19" width="4" height="5" fill="#475569"/>
      <polygon points="15,4 44,18.5 44,32 15,17.5" fill="#1e293b" stroke="#475569" stroke-width="0.8" stroke-linejoin="round"/>
      <polygon class="tv-screen" points="17,6.5 42,19 42,29.5 17,17" fill="#7dd3fc"/>
      <polygon points="17,6.5 29,12.5 24,20.5 17,17" fill="#fff" opacity="0.14"/>
    </svg>`,

  /** 3D isometric filing cabinet with top, side, and 3 drawer fronts. */
  cabinet: () => `
    <svg viewBox="0 0 30 38" aria-hidden="true">
      <polygon points="4,29 15,23.5 26,29 15,34.5" fill="rgba(50,28,70,0.16)"/>
      ${isoBox(15, 4, 10, 9, 23, { top: '#f1f5f9', left: '#cbd5e1', right: '#94a3b8' })}
      <line x1="6" y1="15.5" x2="16" y2="20.5" stroke="#94a3b8" stroke-width="0.6"/>
      <line x1="6" y1="22.5" x2="16" y2="27.5" stroke="#94a3b8" stroke-width="0.6"/>
      <line x1="9.5" y1="13" x2="12.5" y2="14.5" stroke="#475569" stroke-width="1.1" stroke-linecap="round"/>
      <line x1="9.5" y1="20" x2="12.5" y2="21.5" stroke="#475569" stroke-width="1.1" stroke-linecap="round"/>
      <line x1="9.5" y1="27" x2="12.5" y2="28.5" stroke="#475569" stroke-width="1.1" stroke-linecap="round"/>
    </svg>`,

  /** 3D cylindrical cat bowl with kibble mound. */
  catBowl: () => `
    <svg viewBox="0 0 24 14" aria-hidden="true">
      <ellipse cx="12" cy="11" rx="10" ry="2.8" fill="rgba(50,28,70,0.16)"/>
      <path d="M3 5.5 L21 5.5 L19 10.5 Q12 13 5 10.5 Z" fill="#60c8f5" stroke="#0284c7" stroke-opacity="0.35" stroke-width="0.5"/>
      <ellipse cx="12" cy="5.5" rx="9" ry="3" fill="#bae6fd"/>
      <ellipse cx="12" cy="5.2" rx="7.2" ry="2.2" fill="#b97a49"/>
      <circle cx="9.5" cy="4.6" r="1.1" fill="#92400e"/><circle cx="13.5" cy="4.4" r="1.1" fill="#92400e"/><circle cx="11.5" cy="5.6" r="1" fill="#a16207"/>
    </svg>`,

  /** 3D isometric wall clock angled for the back NE wall. */
  clock: () => `
    <svg viewBox="0 0 22 24" aria-hidden="true">
      <ellipse cx="11.8" cy="12.4" rx="7.2" ry="8.4" fill="#e879a8" transform="skewY(26.5)"/>
      <ellipse cx="10.5" cy="12" rx="7.2" ry="8.4" fill="#fff" stroke="#f9a8d4" stroke-width="1.3" transform="skewY(26.5)"/>
      <g transform="translate(10.5, 12) skewY(26.5)">
        <path class="clock-hand" d="M0 0 L0 -4.5" stroke="#3a2e4a" stroke-width="1.1" stroke-linecap="round"/>
        <path d="M0 0 L3.4 1.6" stroke="#3a2e4a" stroke-width="1.1" stroke-linecap="round"/>
        <circle r="1" fill="#f472b6"/>
      </g>
    </svg>`,

  /** 3D isometric framed wall art angled for the back NE wall. */
  frame: (sky = '#bfdbfe') => `
    <svg viewBox="0 0 28 28" aria-hidden="true">
      <g transform="translate(2, 2) skewY(26.5)">
        <rect x="1.5" y="1" width="21" height="15" rx="1.2" fill="${woodRight}"/>
        <rect x="0" y="0" width="21" height="15" rx="1.2" fill="#fff" stroke="${woodLeft}" stroke-width="1.3"/>
        <rect x="2" y="2" width="17" height="11" fill="${sky}"/>
        <path d="M2 13 L8 6.5 L12 10 L15 7.5 L19 13 Z" fill="#86efac"/>
        <circle cx="15.5" cy="4.6" r="1.6" fill="#fde68a"/>
      </g>
    </svg>`,

  /** 3D isometric swivel office chair (behind each desk). */
  officeChair: (seat = 'desk') => {
    const palette = seat === 'main'
      ? { top: '#ffd2b3', front: '#f99b6d', side: '#d96b38' }
      : seat === 'review'
        ? { top: '#a7f3d0', front: '#45cc94', side: '#1f9968' }
        : { top: '#d8ccff', front: '#9b7eff', side: '#6e50d6' };
    return `
      <svg viewBox="0 0 46 54" aria-hidden="true">
        <ellipse cx="23" cy="48" rx="12" ry="4.5" fill="rgba(50,28,70,0.18)"/>
        <!-- 5-star caster legs & stem -->
        <path d="M23 44 L13 47 M23 44 L33 47 M23 44 L23 50 M23 44 L16 42 M23 44 L30 42" stroke="#475569" stroke-width="2" stroke-linecap="round"/>
        <rect x="21.4" y="34" width="3.2" height="11" fill="#334155"/>
        <!-- Contoured 3D backrest -->
        ${isoBox(25, 6, 13, 4.5, 19, { top: palette.top, left: palette.front, right: palette.side })}
        <!-- Cushioned 3D seat -->
        ${isoBox(21, 24, 14, 12, 5, { top: palette.top, left: palette.front, right: palette.side })}
      </svg>`;
  },

  /** 3D isometric wooden desk slab with tapered legs, aligned to the 2:1 grid. */
  deskBase: () => `
    <svg viewBox="0 0 120 76" aria-hidden="true">
      <!-- Soft cast floor shadow -->
      <polygon points="10,48 64,21 112,45 58,72" fill="rgba(60,35,20,0.16)"/>
      <!-- 4 tapered 3D legs -->
      <path d="M22 39 L20 55 L23.5 56.5 L26 41 Z" fill="${woodRight}"/>
      <path d="M58 55 L56.5 70.5 L60.5 72 L62.5 56 Z" fill="${woodDark}"/>
      <path d="M97 38 L95.5 53 L99.5 54.5 L101.5 39 Z" fill="${woodDark}"/>
      <path d="M62 24 L61 36 L64.5 37.5 L65.5 25 Z" fill="${woodRight}" opacity="0.8"/>
      <!-- Thick beveled isometric desktop (+u = 52, +v = 34) -->
      ${isoBox(58, 12, 48, 36, 7.5, { top: '#f5dcb6', left: '#deb078', right: '#b8834b', stroke: 'rgba(105,65,25,0.28)' })}
      <!-- Subtle wood grain highlight on top surface -->
      <polygon points="58,13.5 103,36 69,53 24,30.5" fill="rgba(255,255,255,0.14)"/>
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
