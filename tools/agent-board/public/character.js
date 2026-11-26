// Cute chibi characters drawn as inline SVG: big head, sparkly eyes that can follow the cursor,
// a happy face for greetings, and a white sticker outline. Each persona has a "look" (skin,
// hair, style, accessory, pants); the outfit colour is the persona colour. Parts carry classes so
// CSS can animate blinking, walking legs, typing arms, waving and the happy face.

const defaultLook = { skin: '#f3cfa8', hair: '#6b7280', hairStyle: 'short', accessory: 'none', pants: '#3b3b58' };
const ink = '#2a2440';

/** Full-body character (for the office floor). */
export function characterSvg(persona) {
  return svg(persona, '0 -2 40 62', 'char char-full');
}

/** Head-and-shoulders character (for avatars). */
export function characterHeadSvg(persona) {
  return svg(persona, '4 0 32 34', 'char char-head');
}

function svg(persona, viewBox, className) {
  const look = { ...defaultLook, ...(persona.look ?? {}) };
  const shirt = persona.color ?? '#64748b';
  const shade = 'rgba(0,0,0,0.12)';
  return `
    <svg class="${className}" viewBox="${viewBox}" aria-hidden="true">
      <g class="body-group">
        <g class="leg leg-l"><rect x="15" y="45" width="4.6" height="9" rx="2.3" fill="${look.pants}"/><ellipse cx="16.8" cy="55" rx="3.6" ry="2.1" fill="${ink}"/></g>
        <g class="leg leg-r"><rect x="20.4" y="45" width="4.6" height="9" rx="2.3" fill="${look.pants}"/><ellipse cx="23.2" cy="55" rx="3.6" ry="2.1" fill="${ink}"/></g>
        <g class="arm arm-l"><rect x="9" y="33" width="4.6" height="10" rx="2.3" fill="${shirt}"/><circle cx="11.3" cy="43.2" r="2.5" fill="${look.skin}"/></g>
        <g class="arm arm-r"><rect x="26.4" y="33" width="4.6" height="10" rx="2.3" fill="${shirt}"/><circle cx="28.7" cy="43.2" r="2.5" fill="${look.skin}"/></g>
        <path d="M12 39 Q12 31 20 31 Q28 31 28 39 L28 45 Q28 48 25 48 L15 48 Q12 48 12 45 Z" fill="${shirt}"/>
        <path d="M12 43 Q20 46 28 43 L28 45 Q28 48 25 48 L15 48 Q12 48 12 45 Z" fill="${shade}"/>
        <circle cx="20" cy="38.5" r="1.1" fill="rgba(255,255,255,0.7)"/>
        ${bodyAccessory(look.accessory)}
      </g>
      <g class="head">
        ${hairBack(look)}
        <ellipse cx="20" cy="31.5" rx="5" ry="1.6" fill="${shade}"/>
        <circle cx="20" cy="18" r="13" fill="${look.skin}"/>
        <ellipse cx="7.4" cy="19" rx="2" ry="2.6" fill="${look.skin}"/><ellipse cx="32.6" cy="19" rx="2" ry="2.6" fill="${look.skin}"/>
        <g class="eyes-open">
          <ellipse cx="15" cy="19.5" rx="2.5" ry="3" fill="${ink}"/><ellipse cx="25" cy="19.5" rx="2.5" ry="3" fill="${ink}"/>
          <g class="pupils">
            <circle cx="15.9" cy="18.3" r="1.05" fill="white"/><circle cx="25.9" cy="18.3" r="1.05" fill="white"/>
            <circle cx="14.3" cy="20.8" r="0.5" fill="white" opacity="0.85"/><circle cx="24.3" cy="20.8" r="0.5" fill="white" opacity="0.85"/>
          </g>
        </g>
        <g class="eyes-happy" fill="none" stroke="${ink}" stroke-width="1.5" stroke-linecap="round">
          <path d="M12.6 20.4 Q15 17.2 17.4 20.4"/><path d="M22.6 20.4 Q25 17.2 27.4 20.4"/>
        </g>
        <ellipse cx="11.6" cy="23.6" rx="2.6" ry="1.6" fill="#ff8fab" opacity="0.6"/>
        <ellipse cx="28.4" cy="23.6" rx="2.6" ry="1.6" fill="#ff8fab" opacity="0.6"/>
        <path class="mouth mouth-smile" d="M18.4 24.2 Q20 25.8 21.6 24.2" fill="none" stroke="${ink}" stroke-width="1.1" stroke-linecap="round"/>
        <path class="mouth mouth-open" d="M17.8 23.8 Q20 23.6 22.2 23.8 Q21.6 27 20 27 Q18.4 27 17.8 23.8 Z" fill="#c2414b"/>
        ${hairFront(look)}
        ${headAccessory(look.accessory)}
      </g>
    </svg>`;
}

function hairBack(look) {
  const h = look.hair;
  switch (look.hairStyle) {
    case 'long':
      return `<path d="M6.5 33 Q3.5 5 20 4.5 Q36.5 5 33.5 33 Q30 35 27 33 L13 33 Q10 35 6.5 33 Z" fill="${h}"/>`;
    case 'ponytail':
      return `<ellipse cx="33.5" cy="19" rx="3.6" ry="8" fill="${h}" transform="rotate(20 33.5 19)"/>`;
    case 'bun':
      return `<circle cx="20" cy="3.6" r="5" fill="${h}"/>`;
    default:
      return '';
  }
}

function hairFront(look) {
  const h = look.hair;
  switch (look.hairStyle) {
    case 'spiky':
      return `<path d="M7 18 L7.6 8 L11.5 10.5 L13.5 3 L17.5 8 L21 1.5 L23.5 7.5 L28 3.5 L29 10 L33 8.5 L33 18 Q29.5 10.5 20 10.5 Q10.5 10.5 7 18 Z" fill="${h}"/>`;
    case 'bob':
      return `<path d="M6 24 Q4.5 4.5 20 4.5 Q35.5 4.5 34 24 L31 24 Q31.5 12 25 10.5 Q21 14 12 12 Q9 15 9 24 Z" fill="${h}"/>`;
    case 'curly':
      return [[9, 12, 4.6], [13, 7.5, 4.6], [20, 5.5, 5], [27, 7.5, 4.6], [31, 12, 4.6]]
        .map(([cx, cy, r]) => `<circle cx="${cx}" cy="${cy}" r="${r}" fill="${h}"/>`).join('');
    case 'long':
    case 'bun':
    case 'ponytail':
    case 'short':
    default:
      return `<path d="M7 17.5 Q7 4.5 20 4.5 Q33 4.5 33 17.5 Q30 10 23 10.5 Q18.5 13.5 12.5 12 Q9 14 7 17.5 Z" fill="${h}"/>`;
  }
}

function headAccessory(accessory) {
  switch (accessory) {
    case 'glasses':
      return `<g fill="rgba(255,255,255,0.18)" stroke="${ink}" stroke-width="1"><circle cx="15" cy="19.5" r="4"/><circle cx="25" cy="19.5" r="4"/></g><path d="M19 19.3 L21 19.3" stroke="${ink}" stroke-width="1"/>`;
    case 'headset':
      return `<path d="M6.5 19 Q6.5 2.5 20 2.5 Q33.5 2.5 33.5 19" fill="none" stroke="#374151" stroke-width="2"/>
        <rect x="4.3" y="15.5" width="4.4" height="7.5" rx="2" fill="#374151"/><rect x="31.3" y="15.5" width="4.4" height="7.5" rx="2" fill="#374151"/>
        <path d="M6.5 22.5 Q8.5 28 15 27" fill="none" stroke="#374151" stroke-width="1.1"/><circle cx="15.3" cy="27" r="1.2" fill="#374151"/>`;
    case 'beanie':
      return `<path d="M6.8 14.5 Q7 1.5 20 1.5 Q33 1.5 33.2 14.5 Z" fill="#c2410c"/><rect x="6" y="12.2" width="28" height="4.2" rx="2.1" fill="#9a3412"/><circle cx="20" cy="1.4" r="2.8" fill="#fdba74"/>`;
    case 'cap':
      return `<path d="M7 13.5 Q7.5 2.5 20 2.5 Q32.5 2.5 33 13.5 Z" fill="#16a34a"/><path d="M20 12.3 L38 13 Q38 15.4 32 15.4 L20 14.8 Z" fill="#15803d"/><circle cx="20" cy="2.8" r="1.2" fill="#15803d"/>`;
    case 'bow':
      return `<g transform="translate(28 6.5) rotate(18)"><path d="M0 0 L-6 -4.2 L-6 4.2 Z M0 0 L6 -4.2 L6 4.2 Z" fill="#f472b6"/><circle r="1.7" fill="#db2777"/></g>`;
    case 'antenna':
      return `<g stroke="${ink}" stroke-width="1" fill="none"><path d="M15 6 Q12 -0.5 9.5 0"/><path d="M25 6 Q28 -0.5 30.5 0"/></g>
        <circle cx="9.5" cy="0.3" r="2" fill="#facc15"/><circle cx="30.5" cy="0.3" r="2" fill="#facc15"/>`;
    default:
      return '';
  }
}

function bodyAccessory(accessory) {
  switch (accessory) {
    case 'clipboard':
      return `<g class="prop"><rect x="27" y="36" width="8" height="10" rx="1.2" fill="#fef3c7" stroke="#92400e" stroke-width="0.8"/>
        <rect x="29.5" y="35" width="3" height="2" rx="0.6" fill="#92400e"/><path d="M28.5 39.5 H33.5 M28.5 41.5 H33.5 M28.5 43.5 H31.5" stroke="#b45309" stroke-width="0.6"/></g>`;
    case 'magnifier':
      return `<g class="prop"><circle cx="33" cy="40" r="3.4" fill="rgba(186,230,253,0.75)" stroke="#475569" stroke-width="1.3"/><path d="M31 42.6 L29.4 45" stroke="#475569" stroke-width="1.7" stroke-linecap="round"/></g>`;
    default:
      return '';
  }
}
