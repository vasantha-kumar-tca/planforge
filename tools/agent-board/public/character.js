// Cute chibi characters drawn as inline SVG. Each persona has a "look" (skin, hair, style,
// accessory); the outfit colour is the persona colour. Parts carry classes so CSS can animate
// blinking, walking legs and typing arms.

const defaultLook = { skin: '#e8c39e', hair: '#6b7280', hairStyle: 'short', accessory: 'none', pants: '#3b3b58' };
const ink = '#2a2440';

/** Full-body character (for the office floor). */
export function characterSvg(persona) {
  return svg(persona, '0 0 40 60', 'char char-full');
}

/** Head-and-shoulders character (for avatars). */
export function characterHeadSvg(persona) {
  return svg(persona, '5 0 30 34', 'char char-head');
}

function svg(persona, viewBox, className) {
  const look = { ...defaultLook, ...(persona.look ?? {}) };
  const shirt = persona.color ?? '#64748b';
  return `
    <svg class="${className}" viewBox="${viewBox}" aria-hidden="true">
      <g class="leg leg-l"><rect x="14" y="43" width="5" height="12" rx="2.5" fill="${look.pants}"/><ellipse cx="16" cy="56" rx="3.6" ry="2" fill="${ink}"/></g>
      <g class="leg leg-r"><rect x="21" y="43" width="5" height="12" rx="2.5" fill="${look.pants}"/><ellipse cx="24" cy="56" rx="3.6" ry="2" fill="${ink}"/></g>
      <g class="arm arm-l"><rect x="7.5" y="29" width="5" height="12" rx="2.5" fill="${shirt}"/><circle cx="10" cy="41.5" r="2.6" fill="${look.skin}"/></g>
      <g class="arm arm-r"><rect x="27.5" y="29" width="5" height="12" rx="2.5" fill="${shirt}"/><circle cx="30" cy="41.5" r="2.6" fill="${look.skin}"/></g>
      <rect x="11" y="27" width="18" height="19" rx="7" fill="${shirt}"/>
      <path d="M16 27.5 L20 31.5 L24 27.5" fill="none" stroke="rgba(255,255,255,0.6)" stroke-width="1.2" stroke-linecap="round"/>
      ${bodyAccessory(look.accessory)}
      ${hairBack(look)}
      <circle cx="20" cy="17" r="11" fill="${look.skin}"/>
      <g class="eyes"><ellipse cx="16" cy="18" rx="1.5" ry="1.9" fill="${ink}"/><ellipse cx="24" cy="18" rx="1.5" ry="1.9" fill="${ink}"/>
        <circle cx="16.5" cy="17.3" r="0.5" fill="white"/><circle cx="24.5" cy="17.3" r="0.5" fill="white"/></g>
      <circle cx="13.3" cy="21.3" r="1.9" fill="#f9a8d4" opacity="0.75"/><circle cx="26.7" cy="21.3" r="1.9" fill="#f9a8d4" opacity="0.75"/>
      <path class="mouth" d="M18 22.6 Q20 24.6 22 22.6" fill="none" stroke="${ink}" stroke-width="1" stroke-linecap="round"/>
      ${hairFront(look)}
      ${headAccessory(look.accessory)}
    </svg>`;
}

function hairBack(look) {
  const h = look.hair;
  switch (look.hairStyle) {
    case 'long':
      return `<path d="M8.5 30 Q6 6 20 5.5 Q34 6 31.5 30 Z" fill="${h}"/>`;
    case 'ponytail':
      return `<ellipse cx="32" cy="17" rx="3.2" ry="7" fill="${h}" transform="rotate(18 32 17)"/>`;
    case 'bun':
      return `<circle cx="20" cy="4.5" r="4.2" fill="${h}"/>`;
    default:
      return '';
  }
}

function hairFront(look) {
  const h = look.hair;
  switch (look.hairStyle) {
    case 'spiky':
      return `<path d="M8.8 17 L9.5 8 L13 10.5 L15 4 L18.5 8.5 L21.5 3 L24 8.5 L27.5 5 L28.5 10.5 L31.2 9.5 L31.2 17 Q28 11 20 11 Q12 11 8.8 17 Z" fill="${h}"/>`;
    case 'bob':
      return `<path d="M8 21 Q7 5 20 5 Q33 5 32 21 L29.5 21 Q30 11.5 20 11 Q10 11.5 10.5 21 Z" fill="${h}"/>`;
    case 'curly':
      return [[10.5, 11, 4], [14, 7, 4], [20, 5.2, 4.4], [26, 7, 4], [29.5, 11, 4]]
        .map(([cx, cy, r]) => `<circle cx="${cx}" cy="${cy}" r="${r}" fill="${h}"/>`).join('');
    case 'long':
    case 'bun':
    case 'ponytail':
    case 'short':
    default:
      return `<path d="M9 16.5 Q9 5 20 5 Q31 5 31 16.5 Q28 10 20 10.5 Q14 10.5 12 13 Q10.5 14.5 9 16.5 Z" fill="${h}"/>`;
  }
}

function headAccessory(accessory) {
  switch (accessory) {
    case 'glasses':
      return `<g fill="none" stroke="${ink}" stroke-width="0.9"><circle cx="16" cy="18" r="3.1"/><circle cx="24" cy="18" r="3.1"/><path d="M19.1 18 L20.9 18"/></g>`;
    case 'headset':
      return `<path d="M8.5 18 Q8.5 4 20 4 Q31.5 4 31.5 18" fill="none" stroke="#374151" stroke-width="1.8"/>
        <rect x="6.6" y="15.5" width="3.6" height="6" rx="1.5" fill="#374151"/><rect x="29.8" y="15.5" width="3.6" height="6" rx="1.5" fill="#374151"/>
        <path d="M8.5 21 Q10 25.5 15.5 24.5" fill="none" stroke="#374151" stroke-width="1"/>`;
    case 'beanie':
      return `<path d="M8.6 14 Q9 3 20 3 Q31 3 31.4 14 Z" fill="#7c2d12"/><rect x="8" y="12" width="24" height="3.6" rx="1.8" fill="#9a3412"/><circle cx="20" cy="2.6" r="2.2" fill="#fdba74"/>`;
    case 'cap':
      return `<path d="M9 13 Q9.5 4 20 4 Q30.5 4 31 13 Z" fill="#15803d"/><path d="M20 12 L36 12.5 Q36 14.5 31 14.5 L20 14 Z" fill="#166534"/>`;
    case 'bow':
      return `<g transform="translate(27 7) rotate(18)"><path d="M0 0 L-5 -3.5 L-5 3.5 Z M0 0 L5 -3.5 L5 3.5 Z" fill="#f472b6"/><circle r="1.4" fill="#db2777"/></g>`;
    case 'antenna':
      return `<g stroke="${ink}" stroke-width="0.9" fill="none"><path d="M16 7 Q13 1 11 1.5"/><path d="M24 7 Q27 1 29 1.5"/></g>
        <circle cx="11" cy="1.8" r="1.6" fill="#facc15"/><circle cx="29" cy="1.8" r="1.6" fill="#facc15"/>`;
    default:
      return '';
  }
}

function bodyAccessory(accessory) {
  switch (accessory) {
    case 'clipboard':
      return `<g class="prop"><rect x="27" y="33" width="8" height="10" rx="1" fill="#fef3c7" stroke="#92400e" stroke-width="0.8"/>
        <rect x="29.5" y="32" width="3" height="2" rx="0.6" fill="#92400e"/><path d="M28.5 36.5 H33.5 M28.5 38.5 H33.5 M28.5 40.5 H31.5" stroke="#b45309" stroke-width="0.6"/></g>`;
    case 'magnifier':
      return `<g class="prop"><circle cx="33" cy="37" r="3.2" fill="rgba(186,230,253,0.7)" stroke="#475569" stroke-width="1.2"/><path d="M31 39.5 L29.5 42" stroke="#475569" stroke-width="1.6" stroke-linecap="round"/></g>`;
    default:
      return '';
  }
}
