// Illustrated chibi people, drawn as inline SVG with soft outlines and gradient shading.
// Proportions: a big expressive head, a small body in a role outfit, arms with hands, legs and
// shoes. Parts carry classes so CSS can animate them (blink, look at the cursor, walk, sit,
// type, wave, happy face).
//
// A persona "look" sets: skin, hair, hairStyle, accessory, pants, and optionally outfit and eyes.
// Without an outfit, one is chosen to suit the accessory (clipboard → cardigan, and so on).

import { hashOf, nearestSkin } from './persona-generator.js';

const ink = '#3d2b3f';
const outline = `stroke="${ink}" stroke-width="1.15" stroke-linejoin="round" stroke-linecap="round"`;
const defaultLook = { skin: '#e8b887', hair: '#5b4031', hairStyle: 'short', accessory: 'none', pants: '#4a4e69' };
const outfitForAccessory = {
  clipboard: 'cardigan', glasses: 'turtleneck', beanie: 'hoodie', headset: 'jacket',
  bow: 'overalls', magnifier: 'labcoat', cap: 'polo', antenna: 'stripes', none: 'hoodie',
};
const irisColors = ['#6b3f2a', '#2f6db5', '#3f8a5d', '#7c4dbe', '#8a5a2b'];

/** Full-body character (for the office floor). */
export function characterSvg(persona) {
  return svg(persona, '4 0 52 80', 'char char-full');
}

/** Head-and-shoulders character (for avatars). */
export function characterHeadSvg(persona) {
  return svg(persona, '9 4 42 42', 'char char-head');
}

/** The skin tone a persona is drawn with, so the hands on the desk keyboard match the character. */
export function skinToneOf(persona) {
  return nearestSkin(persona.look?.skin ?? defaultLook.skin);
}

/** The sleeve a persona is drawn with (a CSS colour or gradient), so the arms on the desk keyboard match the character. */
export function sleeveOf(persona) {
  const look = { ...defaultLook, ...(persona.look ?? {}) };
  const color = persona.color ?? '#8b9bb4';
  return sleeveFill(outfitOf(look), `linear-gradient(135deg, ${tint(color, 30)}, ${color} 50%, ${tint(color, -30)})`);
}

function outfitOf(look) {
  return look.outfit ?? outfitForAccessory[look.accessory] ?? 'hoodie';
}

/** White coats and cream overalls have fixed sleeves; every other outfit uses the persona's cloth. */
function sleeveFill(outfit, cloth) {
  return outfit === 'labcoat' ? '#fbfbff' : outfit === 'overalls' ? '#fff7ed' : cloth;
}

function svg(persona, viewBox, className) {
  const look = { ...defaultLook, ...(persona.look ?? {}) };
  look.skin = nearestSkin(look.skin); // overrides from agent-board.json stay in the natural range
  const outfit = outfitOf(look);
  const color = persona.color ?? '#8b9bb4';
  const iris = look.eyes ?? irisColors[hashOf(persona.nickname ?? color) % irisColors.length];
  // Same look => same ids, and identical <defs> make duplicate ids on a page harmless. Stable ids stop live patching from rewriting avatar attributes.
  const id = `c${hashOf(JSON.stringify([look, color, iris])).toString(36)}`;
  const c = { id, look, color, iris, light: tint(color, 22), dark: tint(color, -22), skinDark: tint(look.skin, -12), hairDark: tint(look.hair, -25) };

  return `
    <svg class="${className}" viewBox="${viewBox}" aria-hidden="true">
      <defs>
        <radialGradient id="${id}-skin" cx="36%" cy="28%" r="80%"><stop offset="0" stop-color="${tint(look.skin, 16)}"/><stop offset="0.5" stop-color="${look.skin}"/><stop offset="1" stop-color="${tint(look.skin, -20)}"/></radialGradient>
        <linearGradient id="${id}-cloth" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${tint(color, 30)}"/><stop offset="0.5" stop-color="${color}"/><stop offset="1" stop-color="${tint(color, -30)}"/></linearGradient>
        <linearGradient id="${id}-hair" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${tint(look.hair, 24)}"/><stop offset="0.45" stop-color="${look.hair}"/><stop offset="1" stop-color="${tint(look.hair, -32)}"/></linearGradient>
        <linearGradient id="${id}-iris" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#241a2e"/><stop offset="0.55" stop-color="${tint(iris, -30)}"/><stop offset="1" stop-color="${tint(iris, 25)}"/></linearGradient>
        <linearGradient id="${id}-vol" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fff" stop-opacity="0.26"/><stop offset="0.45" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#1e0f33" stop-opacity="0.3"/></linearGradient>
        <linearGradient id="${id}-cyl" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#1e0f33" stop-opacity="0.1"/><stop offset="0.28" stop-color="#fff" stop-opacity="0.32"/><stop offset="0.6" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#1e0f33" stop-opacity="0.34"/></linearGradient>
        <radialGradient id="${id}-headshade" cx="36%" cy="30%" r="78%"><stop offset="0.55" stop-color="#3a1030" stop-opacity="0"/><stop offset="1" stop-color="#3a1030" stop-opacity="0.24"/></radialGradient>
        <clipPath id="${id}-headclip"><ellipse cx="30" cy="27.5" rx="16.8" ry="15.6"/></clipPath>
      </defs>
      <g class="figure">
        ${hairBehind(c)}
        <g class="legs">
          <g class="leg leg-l"><rect x="21.6" y="60" width="7" height="10.5" rx="3.2" fill="${look.pants}" ${outline}/><rect x="21.6" y="60" width="7" height="10.5" rx="3.2" fill="url(#${id}-cyl)"/>${shoe(25, c)}</g>
          <g class="leg leg-r"><rect x="31.4" y="60" width="7" height="10.5" rx="3.2" fill="${look.pants}" ${outline}/><rect x="31.4" y="60" width="7" height="10.5" rx="3.2" fill="url(#${id}-cyl)"/>${shoe(35, c)}</g>
        </g>
        <g class="arm arm-l">${arm('l', c, outfit)}</g>
        ${torso(c, outfit)}
        <g class="arm arm-r">${arm('r', c, outfit)}</g>
        ${heldItem(c)}
        <g class="head">
          <circle cx="13.6" cy="30" r="3.2" fill="url(#${id}-skin)" ${outline}/>
          <circle cx="46.4" cy="30" r="3.2" fill="url(#${id}-skin)" ${outline}/>
          <ellipse cx="30" cy="27.5" rx="16.8" ry="15.6" fill="url(#${id}-skin)" ${outline}/>
          <ellipse cx="30" cy="27.5" rx="16.8" ry="15.6" fill="url(#${id}-headshade)"/>
          ${face(c)}
          ${hairShadow(c)}
          ${hairFront(c)}
          <path d="M44.6 21 Q47.6 28 44.2 36.4" stroke="#cfe3ff" stroke-opacity="0.55" stroke-width="1.1" fill="none" stroke-linecap="round"/>
          ${headAccessory(c)}
        </g>
      </g>
    </svg>`;
}

// ---------------------------------------------------------------- Body

function shoe(cx, c) {
  return `<path d="M${cx - 5.2} 72.4 Q${cx - 5.2} 68.6 ${cx} 68.6 Q${cx + 5.2} 68.6 ${cx + 5.2} 72.4 Z" fill="${tint(c.look.pants, -35)}" ${outline}/>
    <path d="M${cx - 5.2} 72.4 Q${cx - 5.2} 68.6 ${cx} 68.6 Q${cx + 5.2} 68.6 ${cx + 5.2} 72.4 Z" fill="url(#${c.id}-vol)"/>
    <path d="M${cx - 3.6} 70 Q${cx - 1} 69.2 ${cx + 1} 69.6" stroke="rgba(255,255,255,0.45)" stroke-width="0.8" fill="none" stroke-linecap="round"/>`;
}

function arm(side, c, outfit) {
  const left = side === 'l';
  const x = left ? 15.6 : 44.4;
  const sleeve = sleeveFill(outfit, `url(#${c.id}-cloth)`);
  const rotate = left ? 14 : -14;
  return `<rect x="${x - 3.3}" y="45.5" width="6.6" height="12.5" rx="3.3" fill="${sleeve}" ${outline} transform="rotate(${rotate} ${x} 46)"/>
    <rect x="${x - 3.3}" y="45.5" width="6.6" height="12.5" rx="3.3" fill="url(#${c.id}-cyl)" transform="rotate(${rotate} ${x} 46)"/>
    <circle cx="${left ? 13.4 : 46.6}" cy="58" r="2.8" fill="url(#${c.id}-skin)" ${outline}/>
    <circle cx="${left ? 13.4 : 46.6}" cy="58" r="2.8" fill="url(#${c.id}-vol)"/>`;
}

/** The outfit plus volume: a light-to-dark sweep over the body and a soft shadow under the chin. */
function torso(c, outfit) {
  return `${outfitBase(c, outfit)}
    <path d="${bodyPath}" fill="url(#${c.id}-vol)"/>
    <path d="M20 50 Q18.8 56 19.4 60.4" stroke="#fff" stroke-opacity="0.3" stroke-width="1.2" fill="none" stroke-linecap="round"/>
    <path d="M40.6 48 Q41.6 54 40.8 60" stroke="#cfe3ff" stroke-opacity="0.4" stroke-width="1" fill="none" stroke-linecap="round"/>
    <ellipse cx="30" cy="44.8" rx="7.4" ry="2.4" fill="#2a0f2e" opacity="0.2"/>`;
}

const bodyPath = 'M18.4 50 Q18.4 43.6 24.6 43.6 L35.4 43.6 Q41.6 43.6 41.6 50 L42.4 60.6 Q42.4 63 40 63 L20 63 Q17.6 63 17.6 60.6 Z';

function outfitBase(c, outfit) {
  const body = bodyPath;
  const cloth = `<path d="${body}" fill="url(#${c.id}-cloth)" ${outline}/>`;
  const neck = `<rect x="27" y="40.5" width="6" height="4.6" rx="1.5" fill="${c.skinDark}"/>`;
  const shade = `<path d="M18 58 Q30 61.5 42 58 L42.4 60.6 Q42.4 63 40 63 L20 63 Q17.6 63 17.6 60.6 Z" fill="rgba(0,0,0,0.08)"/>`;
  switch (outfit) {
    case 'cardigan':
      return `${neck}${cloth}<path d="M26 43.8 L30 52 L34 43.8 Z" fill="#fffaf2" ${outline}/>
        <path d="M30 52 L30 62.5" stroke="${c.dark}" stroke-width="0.9"/>
        <circle cx="28.4" cy="55" r="0.8" fill="${ink}"/><circle cx="28.4" cy="58.6" r="0.8" fill="${ink}"/>${shade}`;
    case 'turtleneck':
      return `${neck}${cloth}<rect x="24.4" y="41.6" width="11.2" height="4.6" rx="2.3" fill="${c.light}" ${outline}/>
        <path d="M23 52 L37 52 M22.4 55.5 L37.6 55.5" stroke="${c.dark}" stroke-width="0.6" opacity="0.5"/>${shade}`;
    case 'jacket':
      return `${neck}${cloth}<path d="M24.6 43.6 L27.6 48 L30 46 L32.4 48 L35.4 43.6" fill="${c.light}" ${outline}/>
        <path d="M30 46.4 L30 62.6" stroke="#e2e8f0" stroke-width="1.1"/><rect x="21" y="55.4" width="5" height="3" rx="1" fill="${c.dark}"/>${shade}`;
    case 'overalls':
      return `${neck}<path d="${body}" fill="#fff7ed" ${outline}/>
        <path d="M21.6 52 L38.4 52 L39 62.6 L21 62.6 Z" fill="url(#${c.id}-cloth)" ${outline}/>
        <path d="M23 52 L24.4 44 M37 52 L35.6 44" stroke="${c.dark}" stroke-width="2"/>
        <circle cx="23.4" cy="52.8" r="0.9" fill="#fde68a"/><circle cx="36.6" cy="52.8" r="0.9" fill="#fde68a"/>
        <rect x="27" y="55" width="6" height="4" rx="1.2" fill="${c.dark}"/>`;
    case 'labcoat':
      return `${neck}<path d="${body}" fill="#fbfbff" ${outline}/>
        <path d="M26 43.8 L30 51 L34 43.8 Z" fill="url(#${c.id}-cloth)" ${outline}/>
        <path d="M26 43.8 L28.4 53 M34 43.8 L31.6 53" stroke="#cbd5e1" stroke-width="0.9" fill="none"/>
        <rect x="33.6" y="54.6" width="5" height="4.2" rx="0.8" fill="none" stroke="#cbd5e1" stroke-width="0.8"/><path d="M35 54.6 L35 52.6" stroke="#3b82f6" stroke-width="1"/>
        <path d="M18 58 Q30 61.5 42 58 L42.4 60.6 Q42.4 63 40 63 L20 63 Q17.6 63 17.6 60.6 Z" fill="rgba(0,0,0,0.04)"/>`;
    case 'polo':
      return `${neck}${cloth}<path d="M25 43.8 L28.4 47.6 L30 45.2 L31.6 47.6 L35 43.8 Z" fill="${c.light}" ${outline}/>
        <path d="M30 45.4 L30 50.4" stroke="${c.dark}" stroke-width="0.8"/><circle cx="30" cy="48.4" r="0.6" fill="#fff"/>${shade}`;
    case 'stripes':
      return `${neck}${cloth}<clipPath id="${c.id}-clip"><path d="${body}"/></clipPath>
        <g clip-path="url(#${c.id}-clip)" fill="#3d2b3f" opacity="0.75"><rect x="16" y="48" width="28" height="2.6"/><rect x="16" y="53.4" width="28" height="2.6"/><rect x="16" y="58.8" width="28" height="2.6"/></g>
        <path d="${body}" fill="none" ${outline}/>`;
    case 'hoodie':
    default:
      return `${neck}${cloth}<path d="M22.4 44.6 Q30 50 37.6 44.6" fill="none" stroke="${c.dark}" stroke-width="1.6" stroke-linecap="round"/>
        <path d="M28 47.4 L27.6 51.6 M32 47.4 L32.4 51.6" stroke="#fff" stroke-width="0.8" stroke-linecap="round"/>
        <path d="M24 56 L36 56 L35 61 L25 61 Z" fill="${c.dark}" opacity="0.35"/>${shade}`;
  }
}

// ---------------------------------------------------------------- Face

function face(c) {
  const brow = c.hairDark;
  return `
    <path d="M19.6 21.6 Q22.4 20 25.2 21.4" stroke="${brow}" stroke-width="1.2" fill="none" stroke-linecap="round"/>
    <path d="M34.8 21.4 Q37.6 20 40.4 21.6" stroke="${brow}" stroke-width="1.2" fill="none" stroke-linecap="round"/>
    <g class="eyes-open">
      <ellipse class="eye" cx="23.4" cy="28.6" rx="3.3" ry="4.1" fill="url(#${c.id}-iris)"/>
      <ellipse class="eye" cx="36.6" cy="28.6" rx="3.3" ry="4.1" fill="url(#${c.id}-iris)"/>
      <g class="shine"><circle cx="24.6" cy="27" r="1.35" fill="#fff"/><circle cx="37.8" cy="27" r="1.35" fill="#fff"/>
        <circle cx="22.4" cy="30.4" r="0.6" fill="#fff" opacity="0.85"/><circle cx="35.6" cy="30.4" r="0.6" fill="#fff" opacity="0.85"/></g>
    </g>
    <g class="eyes-happy" fill="none" stroke="${ink}" stroke-width="1.5" stroke-linecap="round">
      <path d="M20.2 29.4 Q23.4 25.6 26.6 29.4"/><path d="M33.4 29.4 Q36.6 25.6 39.8 29.4"/>
    </g>
    <ellipse cx="18.8" cy="33.6" rx="3" ry="1.8" fill="#ff8fab" opacity="0.45"/>
    <ellipse cx="41.2" cy="33.6" rx="3" ry="1.8" fill="#ff8fab" opacity="0.45"/>
    <path d="M29.4 32.4 Q30 33.3 30.6 32.4" stroke="${c.skinDark}" stroke-width="1" fill="none" stroke-linecap="round"/>
    <path class="mouth mouth-smile" d="M27.6 35.4 Q30 37.6 32.4 35.4" stroke="${ink}" stroke-width="1.15" fill="none" stroke-linecap="round"/>
    <g class="mouth mouth-open"><path d="M27 35 Q30 34.7 33 35 Q32.2 39.6 30 39.6 Q27.8 39.6 27 35 Z" fill="#b83250" ${outline}/>
      <ellipse cx="30" cy="38.3" rx="1.7" ry="0.9" fill="#ff8fa3"/></g>`;
}

// ---------------------------------------------------------------- Hair

function hairBehind(c) {
  const h = `url(#${c.id}-hair)`;
  switch (c.look.hairStyle) {
    case 'long':
      return `<path d="M11.6 48 Q7 10 30 9 Q53 10 48.4 48 Q44 51 40.4 47.6 L40 30 L20 30 L19.6 47.6 Q16 51 11.6 48 Z" fill="${h}" ${outline}/>`;
    case 'bob':
      return `<path d="M11.6 37.6 Q9 9 30 8.6 Q51 9 48.4 37.6 Q45.6 39.6 42.6 37.6 L42 27 L18 27 L17.4 37.6 Q14.4 39.6 11.6 37.6 Z" fill="${h}" ${outline}/>`;
    case 'bun':
      return `<circle cx="30" cy="8.4" r="6.6" fill="${h}" ${outline}/><path d="M26.6 6 Q29 4 31.6 4.8" stroke="rgba(255,255,255,0.4)" stroke-width="1" fill="none" stroke-linecap="round"/>`;
    case 'ponytail':
      return `<ellipse cx="47.6" cy="31" rx="4.6" ry="10.6" fill="${h}" ${outline} transform="rotate(24 47.6 31)"/>`;
    case 'curly':
      return [[13.6, 22], [12.8, 31], [46.4, 22], [47.2, 31]]
        .map(([x, y]) => `<circle cx="${x}" cy="${y}" r="5" fill="${h}" ${outline}/>`).join('');
    default:
      return '';
  }
}

/** The fringe casts a soft shadow onto the forehead (the same shape, shifted down, clipped to the head). */
function hairShadow(c) {
  const front = hairFront(c, { fill: 'fill="#2a0f2e" fill-opacity="0.2"', stroke: 'stroke="none"', highlight: false });
  return `<g clip-path="url(#${c.id}-headclip)"><g transform="translate(0.6 2.2)">${front}</g></g>`;
}

/** The fringe. `fill` and `stroke` are attribute text, so the shadow can draw the same shape flat and unoutlined. */
function hairFront(c, { fill = `fill="url(#${c.id}-hair)"`, stroke = outline, highlight = true } = {}) {
  const shine = !highlight ? '' : `<path d="M18.6 15.6 Q22 11.6 27 11" stroke="rgba(255,255,255,0.45)" stroke-width="1.3" fill="none" stroke-linecap="round"/>`;
  switch (c.look.hairStyle) {
    case 'spiky':
      return `<path d="M13 25 L13.6 14 L18 16.6 L20 9 L24.6 14 L28.6 6.4 L32 13.6 L37 8.4 L38.4 15.4 L43 13 L47 25 Q43 18.4 37 18 Q33 21.6 26 19.4 Q19.6 21.4 13 25 Z" ${fill} ${stroke}/>${shine}`;
    case 'bob':
      return `<path d="M13.6 26 Q13.4 10.4 30 10 Q46.6 10.4 46.4 26 Q43 18 37 17.6 Q32 22 24 18.8 Q18.4 20.6 13.6 26 Z" ${fill} ${stroke}/>${shine}`;
    case 'long':
      return `<path d="M13.4 27 Q13 10.4 30 10 Q47 10.4 46.6 27 Q44.6 19 36 16.6 Q30 22.4 21 18.4 Q16 21.4 13.4 27 Z" ${fill} ${stroke}/>${shine}`;
    case 'curly':
      return [[17, 15.6], [22.6, 11.4], [30, 9.8], [37.4, 11.4], [43, 15.6], [14.4, 21], [45.6, 21]]
        .map(([x, y]) => `<circle cx="${x}" cy="${y}" r="5.4" ${fill} ${stroke}/>`).join('')
        + `<path d="M15 19 Q30 13 45 19 Q30 17 15 19 Z" ${fill}/>`;
    case 'bun':
    case 'ponytail':
    case 'short':
    default:
      return `<path d="M13.2 26 Q12.6 10 30 9.6 Q47.4 10 46.8 26 Q44.4 18.4 37.6 17.2 Q33.4 21.4 26.4 19 Q21 21.6 17 19.6 Q14.6 22 13.2 26 Z" ${fill} ${stroke}/>${shine}`;
  }
}

// ---------------------------------------------------------------- Accessories

function headAccessory(c) {
  switch (c.look.accessory) {
    case 'glasses':
      return `<g ${outline} fill="rgba(255,255,255,0.18)"><circle cx="23.4" cy="28.6" r="5.2"/><circle cx="36.6" cy="28.6" r="5.2"/></g>
        <path d="M28.6 28.2 Q30 27.2 31.4 28.2" ${outline} fill="none"/>
        <path d="M20.6 25.6 L22.4 24.6 M33.8 25.6 L35.6 24.6" stroke="#fff" stroke-width="0.9" stroke-linecap="round" opacity="0.8"/>`;
    case 'headset':
      return `<path d="M11.6 28 Q11.6 7.6 30 7.6 Q48.4 7.6 48.4 28" fill="none" stroke="#334155" stroke-width="2.4"/>
        <rect x="8.4" y="24" width="5.6" height="9.4" rx="2.6" fill="#475569" ${outline}/><rect x="46" y="24" width="5.6" height="9.4" rx="2.6" fill="#475569" ${outline}/>
        <path d="M11.4 33 Q13.6 39.6 21.6 38.4" fill="none" stroke="#334155" stroke-width="1.3"/><circle cx="21.8" cy="38.4" r="1.4" fill="#334155"/>`;
    case 'beanie':
      return `<path d="M13 22.6 Q13.4 5.4 30 5.4 Q46.6 5.4 47 22.6 Z" fill="#e66a3c" ${outline}/>
        <path d="M18 18 L18 8.8 M22.6 18 L22.6 6.8 M27.2 18 L27.2 5.8 M31.8 18 L31.8 5.8 M36.4 18 L36.4 6.6 M41 18 L41 8.4" stroke="#c4502a" stroke-width="0.8"/>
        <rect x="12" y="18.6" width="36" height="5.6" rx="2.8" fill="#c4502a" ${outline}/><circle cx="30" cy="5" r="4.2" fill="#ffd0a8" ${outline}/>`;
    case 'cap':
      return `<path d="M13.4 21 Q14 6.6 30 6.6 Q46 6.6 46.6 21 Z" fill="#22a35a" ${outline}/>
        <path d="M30 19.4 L54.6 20.4 Q54.6 24 46.4 24 L30 23 Z" fill="#15803d" ${outline}/>
        <circle cx="30" cy="13" r="2.6" fill="#fff"/><path d="M29 13 L30 14.2 L31.4 12" stroke="#22a35a" stroke-width="0.8" fill="none"/>`;
    case 'bow':
      return `<g transform="translate(41.6 12) rotate(16)"><path d="M0 0 L-7 -5 L-7 5 Z M0 0 L7 -5 L7 5 Z" fill="#fb7185" ${outline}/><circle r="2" fill="#e11d48" ${outline}/></g>`;
    case 'antenna':
      return `<path d="M14 20 Q30 8 46 20" fill="none" stroke="${ink}" stroke-width="1.6"/>
        <path d="M23 13.4 Q20 5 15.6 4.4 M37 13.4 Q40 5 44.4 4.4" stroke="${ink}" stroke-width="1.2" fill="none"/>
        <circle cx="15.4" cy="4.4" r="2.6" fill="#facc15" ${outline}/><circle cx="44.6" cy="4.4" r="2.6" fill="#facc15" ${outline}/>`;
    default:
      return '';
  }
}

function heldItem(c) {
  switch (c.look.accessory) {
    case 'clipboard':
      return `<g class="prop"><rect x="43.4" y="50.6" width="9" height="11.6" rx="1.4" fill="#fdf6e3" ${outline}/>
        <rect x="46" y="49.4" width="3.8" height="2.4" rx="0.8" fill="#a16207" ${outline}/>
        <path d="M45.2 54.6 H50.6 M45.2 56.8 H50.6 M45.2 59 H48.6" stroke="#d6a35c" stroke-width="0.7"/></g>`;
    case 'magnifier':
      return `<g class="prop"><path d="M47.6 59.6 L50.4 64.4" stroke="#7c5a3a" stroke-width="2.2" stroke-linecap="round"/>
        <circle cx="46.4" cy="56.4" r="4.2" fill="rgba(186,230,253,0.75)" ${outline}/><path d="M44.4 54.6 Q45.4 53.6 46.8 53.6" stroke="#fff" stroke-width="0.9" fill="none" stroke-linecap="round"/></g>`;
    default:
      return '';
  }
}

// ---------------------------------------------------------------- Colour helpers

/** Lightens (positive) or darkens (negative) a #rrggbb colour by a percentage. */
function tint(hex, percent) {
  const n = parseInt(String(hex).replace('#', ''), 16);
  if (Number.isNaN(n)) return hex;
  const adjust = (v) => Math.max(0, Math.min(255, Math.round(v + (percent / 100) * (percent > 0 ? 255 - v : v))));
  const r = adjust((n >> 16) & 255);
  const g = adjust((n >> 8) & 255);
  const b = adjust(n & 255);
  return `#${((1 << 24) | (r << 16) | (g << 8) | b).toString(16).slice(1)}`;
}
