// Cute, fully-3D matte clay figurines (Animal Crossing / gachapon miniature style) for the
// isometric office floor. Built with velvety multi-stop 3D radial shading, soft ambient-occlusion
// cast shadows (hair-on-forehead, chin-on-collar, torso-on-legs), warm bounce light, zero glossy
// plastic reflections, no black traits, and a distinct cute look for every character.

import { hashOf } from './persona-generator.js';

// Warm light-to-peachy matte clay skin palette.
const warmSkins = ['#fee6d4', '#fbdcc6', '#f7d1b6', '#f3c6a5', '#f9d8c0', '#efc09b'];

// Warm natural & cosy pastel hair shades (chestnut, honey, auburn, caramel, cinnamon, rose, taupe).
const warmHairs = ['#a86238', '#d49450', '#8f5434', '#dfb062', '#9e6c52', '#c46c48', '#846b5c', '#d08b94', '#948175'];

// Warm expressive matte eye tones (soft cocoa, hazel, warm amber, sage-brown, soft indigo-slate).
const eyeTones = ['#6b4738', '#5e4c3a', '#785038', '#545f52', '#56526b'];

// Distinct curated cute profiles for each core team member.
const curatedProfiles = {
  sam:   { hair: 'fluffy-part', hairCol: '#c46c48', skin: '#fee6d4', outfit: 'hoodie-vest', acc: 'clipboard',   detail: 'collar',   pants: '#5d6e82', eye: '#6b4738' },
  ari:   { hair: 'double-bun',  hairCol: '#8f5434', skin: '#f7d1b6', outfit: 'cape-knit',   acc: 'glasses-gold', detail: 'scarf',   pants: '#6f5d85', eye: '#56526b' },
  uma:   { hair: 'fluffy-bob',  hairCol: '#846b5c', skin: '#fbdcc6', outfit: 'turtleneck',  acc: 'beret',       detail: 'necklace', pants: '#4f736e', eye: '#545f52' },
  bruno: { hair: 'cozy-crop',   hairCol: '#9e6c52', skin: '#f3c6a5', outfit: 'bomber',      acc: 'beanie',      detail: 'pocket',   pants: '#4f6280', eye: '#5e4c3a' },
  ada:   { hair: 'soft-waves',  hairCol: '#a86238', skin: '#f9d8c0', outfit: 'parka',       acc: 'headset',     detail: 'lanyard',  pants: '#4c6475', eye: '#56526b' },
  fifi:  { hair: 'side-tail',   hairCol: '#dfb062', skin: '#fee6d4', outfit: 'pinafore',    acc: 'ribbon',      detail: 'freckles', pants: '#7b5f82', eye: '#785038' },
  tess:  { hair: 'layered',     hairCol: '#d49450', skin: '#f7d1b6', outfit: 'vest',        acc: 'loupe',       detail: 'collar',   pants: '#5d6773', eye: '#545f52' },
  rex:   { hair: 'swept-puff',  hairCol: '#948175', skin: '#fbdcc6', outfit: 'cardigan',    acc: 'cap',         detail: 'bowtie',   pants: '#516e5c', eye: '#5e4c3a' },
  dot:   { hair: 'wavy-bob',    hairCol: '#d08b94', skin: '#efc09b', outfit: 'sweater',     acc: 'glasses-oval', detail: 'scarf',   pants: '#82674c', eye: '#6b4738' },
};

const hairPool = ['fluffy-part', 'double-bun', 'fluffy-bob', 'cozy-crop', 'soft-waves', 'side-tail', 'layered', 'swept-puff', 'wavy-bob'];
const outfitPool = ['hoodie-vest', 'cape-knit', 'turtleneck', 'bomber', 'parka', 'pinafore', 'vest', 'cardigan', 'sweater'];
const accPool = ['none', 'glasses-gold', 'glasses-oval', 'beret', 'beanie', 'cap', 'headset', 'ribbon', 'clipboard', 'loupe'];
const detailPool = ['collar', 'scarf', 'necklace', 'pocket', 'lanyard', 'freckles', 'bowtie'];
const pantsPool = ['#5d6e82', '#6f5d85', '#4f736e', '#4f6280', '#5d6773', '#516e5c', '#82674c'];

/** Full-body character (for the isometric office floor). */
export function characterSvg(persona) {
  return svg(persona, '4 0 52 80', 'char char-full');
}

/** Head-and-shoulders character (for avatars). */
export function characterHeadSvg(persona) {
  return svg(persona, '9 4 42 42', 'char char-head');
}

/** The matte skin tone a persona is drawn with, so the hands on the desk keyboard match. */
export function skinToneOf(persona) {
  return profileFor(persona).skin;
}

/** The velvety matte sleeve fill so the typing forearms match the character's outfit. */
export function sleeveOf(persona) {
  const profile = profileFor(persona);
  const color = persona.color ?? '#7c93b0';
  if (profile.outfit === 'pinafore' || profile.outfit === 'vest') return '#faf3e8';
  return `linear-gradient(90deg, ${tint(color, 12)}, ${color} 52%, ${tint(color, -22)})`;
}

function profileFor(persona) {
  const key = String(persona.nickname ?? '').trim().toLowerCase();
  if (curatedProfiles[key]) return curatedProfiles[key];
  const seed = `${persona.nickname ?? ''}|${persona.title ?? ''}|${persona.color ?? ''}`;
  const h = hashOf(seed);
  return {
    hair: hairPool[h % hairPool.length],
    hairCol: warmHairs[hashOf(`hc:${seed}`) % warmHairs.length],
    skin: warmSkins[hashOf(`sk:${seed}`) % warmSkins.length],
    outfit: outfitPool[hashOf(`of:${seed}`) % outfitPool.length],
    acc: accPool[hashOf(`ac:${seed}`) % accPool.length],
    detail: detailPool[hashOf(`dt:${seed}`) % detailPool.length],
    pants: pantsPool[hashOf(`pt:${seed}`) % pantsPool.length],
    eye: eyeTones[hashOf(`ey:${seed}`) % eyeTones.length],
  };
}

function svg(persona, viewBox, className) {
  const profile = profileFor(persona);
  const color = persona.color ?? '#7c93b0';
  const id = `clay${hashOf(JSON.stringify([profile, color])).toString(36)}`;

  const c = {
    id, profile, color,
    feature: '#5e4337', // warm cocoa-brown for cute expressions (never harsh black)
    eye: profile.eye ?? '#6b4738',
    skinLit: tint(profile.skin, 10),
    skin: profile.skin,
    skinShade: tint(profile.skin, -15),
    skinDeep: tint(profile.skin, -26),
    clothLit: tint(color, 16),
    cloth: color,
    clothShade: tint(color, -20),
    clothDeep: tint(color, -34),
    hairLit: tint(profile.hairCol, 16),
    hair: profile.hairCol,
    hairShade: tint(profile.hairCol, -20),
    hairDeep: tint(profile.hairCol, -34),
    pantsLit: tint(profile.pants, 10),
    pants: profile.pants,
    pantsShade: tint(profile.pants, -22),
    pantsDeep: tint(profile.pants, -34),
  };

  return `
    <svg class="${className}" viewBox="${viewBox}" aria-hidden="true">
      <defs>
        <!-- Velvety 3D matte clay radial gradients: soft top-left key light, deep core shadow, warm bounce edge (no gloss) -->
        <radialGradient id="${id}-skin" cx="35%" cy="28%" r="74%" fx="30%" fy="24%">
          <stop offset="0" stop-color="${c.skinLit}"/>
          <stop offset="0.52" stop-color="${c.skin}"/>
          <stop offset="0.86" stop-color="${c.skinShade}"/>
          <stop offset="1" stop-color="${tint(c.skinShade, 6)}"/>
        </radialGradient>
        <radialGradient id="${id}-skin-far" cx="34%" cy="28%" r="78%">
          <stop offset="0" stop-color="${c.skin}"/>
          <stop offset="0.65" stop-color="${c.skinShade}"/>
          <stop offset="1" stop-color="${c.skinDeep}"/>
        </radialGradient>
        <radialGradient id="${id}-cloth" cx="32%" cy="22%" r="82%" fx="26%" fy="18%">
          <stop offset="0" stop-color="${c.clothLit}"/>
          <stop offset="0.48" stop-color="${c.cloth}"/>
          <stop offset="0.86" stop-color="${c.clothShade}"/>
          <stop offset="1" stop-color="${c.clothDeep}"/>
        </radialGradient>
        <linearGradient id="${id}-sleeve" x1="0" y1="0" x2="1" y2="0.15">
          <stop offset="0" stop-color="${c.clothLit}"/>
          <stop offset="0.46" stop-color="${c.cloth}"/>
          <stop offset="1" stop-color="${c.clothShade}"/>
        </linearGradient>
        <radialGradient id="${id}-hair" cx="34%" cy="22%" r="80%" fx="28%" fy="18%">
          <stop offset="0" stop-color="${c.hairLit}"/>
          <stop offset="0.5" stop-color="${c.hair}"/>
          <stop offset="0.86" stop-color="${c.hairShade}"/>
          <stop offset="1" stop-color="${c.hairDeep}"/>
        </radialGradient>
        <linearGradient id="${id}-pants" x1="0" y1="0" x2="1" y2="0.1">
          <stop offset="0" stop-color="${c.pantsLit}"/>
          <stop offset="0.45" stop-color="${c.pants}"/>
          <stop offset="1" stop-color="${c.pantsShade}"/>
        </linearGradient>
        <radialGradient id="${id}-blush" cx="50%" cy="50%" r="50%">
          <stop offset="0" stop-color="#f58b8b" stop-opacity="0.62"/>
          <stop offset="1" stop-color="#f58b8b" stop-opacity="0"/>
        </radialGradient>
        <radialGradient id="${id}-eye" cx="42%" cy="38%" r="65%">
          <stop offset="0" stop-color="${tint(c.eye, 18)}"/>
          <stop offset="0.6" stop-color="${c.eye}"/>
          <stop offset="1" stop-color="${tint(c.eye, -20)}"/>
        </radialGradient>
        <clipPath id="${id}-headclip">
          <path d="M14.2 26.5 C14.2 15.2 20.8 11.4 30.1 11.4 C39.4 11.4 45.8 15.2 45.8 26.5 C45.8 35.6 39.2 41.4 30.1 41.4 C21 41.4 14.2 35.6 14.2 26.5 Z"/>
        </clipPath>
      </defs>
      <g class="figure">
        ${hairBehind(c)}
        <g class="legs">
          <!-- Far leg (tucked slightly higher & deeper shaded for 3D isometric depth) -->
          <g class="leg leg-r">
            <rect x="31.4" y="59.4" width="6.4" height="10.8" rx="3.2" fill="${c.pantsShade}"/>
            ${boot(34.8, 71.8, true)}
          </g>
          <!-- Near leg -->
          <g class="leg leg-l">
            <rect x="22.2" y="60.2" width="6.6" height="11.2" rx="3.3" fill="url(#${id}-pants)"/>
            ${boot(25.6, 73.2, false)}
          </g>
        </g>
        <g class="arm arm-r">${arm('r', c)}</g>
        ${torso(c)}
        <g class="arm arm-l">${arm('l', c)}</g>
        ${heldProp(c)}
        <g class="head">
          <!-- Soft 3D neck -->
          <rect x="27" y="38.2" width="6" height="5.4" rx="2.6" fill="${c.skinShade}"/>
          <!-- Round cute 3D ears (far ear smaller & shaded) -->
          <ellipse cx="45.6" cy="28.6" rx="2.7" ry="3.1" fill="url(#${id}-skin-far)"/>
          <ellipse cx="14.4" cy="29.0" rx="3.1" ry="3.3" fill="url(#${id}-skin)"/>
          <ellipse cx="14.8" cy="29.3" rx="1.4" ry="1.6" fill="${c.skinShade}" opacity="0.65"/>
          <!-- Plump, adorable 3D clay head with soft chubby lower cheeks -->
          <path d="M14.2 26.5 C14.2 15.2 20.8 11.4 30.1 11.4 C39.4 11.4 45.8 15.2 45.8 26.5 C45.8 35.6 39.2 41.4 30.1 41.4 C21 41.4 14.2 35.6 14.2 26.5 Z" fill="url(#${id}-skin)"/>
          <!-- Soft matte ambient-occlusion shadow under the chin/jaw curve -->
          <path d="M16.5 34 Q30 41.6 43.5 34 Q39 41.2 30.1 41.4 Q21 41.2 16.5 34 Z" fill="${c.skinDeep}" opacity="0.22"/>
          ${face(c)}
          <!-- Soft 3D cast shadow of the hair onto the forehead -->
          <g clip-path="url(#${id}-headclip)" opacity="0.18"><g transform="translate(0.7 2.2)">${hairFront(c, '#6b3e2e')}</g></g>
          ${hairFront(c)}
          ${headAccessory(c)}
        </g>
      </g>
    </svg>`;
}

// ---------------------------------------------------------------- Cute Matte Expressive Face

function face(c) {
  const f = c.feature;
  const freckles = c.profile.detail === 'freckles'
    ? `<g fill="#c98664" opacity="0.58">
        <circle cx="20.6" cy="31.8" r="0.6"/><circle cx="22.4" cy="32.4" r="0.55"/><circle cx="21.2" cy="33.4" r="0.5"/>
        <circle cx="37.8" cy="32.2" r="0.55"/><circle cx="39.6" cy="31.6" r="0.6"/><circle cx="38.8" cy="33.2" r="0.5"/>
      </g>`
    : '';
  return `
    <!-- Soft curved eyebrows -->
    <path d="M21.4 22.8 Q24.2 21.3 26.8 22.6 M33.6 22.6 Q36.2 21.3 39.0 22.8" stroke="${c.hairShade}" stroke-width="1.2" fill="none" stroke-linecap="round" opacity="0.88"/>
    <!-- Cute warm matte oval eyes (soft warm tint, no glossy white orbs) -->
    <g class="eyes-open">
      <ellipse class="eye" cx="24.2" cy="28.2" rx="2.5" ry="3.1" fill="url(#${c.id}-eye)"/>
      <ellipse class="eye" cx="36.2" cy="28.1" rx="2.4" ry="3.0" fill="url(#${c.id}-eye)"/>
      <circle cx="23.4" cy="27.2" r="0.7" fill="#fff7ee" opacity="0.65"/>
      <circle cx="35.4" cy="27.1" r="0.65" fill="#fff7ee" opacity="0.65"/>
    </g>
    <g class="eyes-happy" fill="none" stroke="${f}" stroke-width="1.55" stroke-linecap="round">
      <path d="M21.4 28.8 Q24.2 25.4 27 28.8"/><path d="M33.4 28.8 Q36.2 25.4 39 28.8"/>
    </g>
    <!-- Soft rosy clay cheeks -->
    <ellipse cx="19.6" cy="32.4" rx="3.8" ry="2.2" fill="url(#${c.id}-blush)"/>
    <ellipse cx="40.6" cy="32.2" rx="3.6" ry="2.1" fill="url(#${c.id}-blush)"/>
    ${freckles}
    <!-- Tiny cute 3D button nose -->
    <ellipse cx="30.2" cy="31.3" rx="1.1" ry="0.75" fill="${c.skinShade}"/>
    <!-- Sweet smile -->
    <path class="mouth mouth-smile" d="M27.6 34.2 Q30.2 36.8 32.8 34.1" stroke="${f}" stroke-width="1.25" fill="none" stroke-linecap="round"/>
    <g class="mouth mouth-open">
      <path d="M27.4 34 Q30.2 33.6 33 34 Q32.2 38.2 30.2 38.2 Q28.2 38.2 27.4 34 Z" fill="#c75d6a"/>
      <ellipse cx="30.2" cy="37.1" rx="1.5" ry="0.8" fill="#f08f99"/>
    </g>`;
}

// ---------------------------------------------------------------- Plush 3D Matte Hairstyles

function hairBehind(c) {
  const h = `url(#${c.id}-hair)`;
  switch (c.profile.hair) {
    case 'soft-waves':
      return `<path d="M12.6 45 Q10.4 13.5 30 10.6 Q49.6 13.5 47.4 45 Q43.2 48 39.2 44.5 L38.6 28 L21.4 28 L20.8 44.5 Q16.8 48 12.6 45 Z" fill="${h}"/>`;
    case 'fluffy-bob':
      return `<path d="M12.4 36.5 Q11 12.5 30 10.6 Q49 12.5 47.6 36.5 Q43.8 39 40 36 L39.4 24 L20.6 24 L20 36 Q16.2 39 12.4 36.5 Z" fill="${h}"/>`;
    case 'wavy-bob':
      return `<path d="M12 37.5 Q10.2 26 13.5 13 Q30 9.6 46.5 13 Q49.8 26 48 37.5 Q43.5 40 40 36.8 L20 36.8 Q16.5 40 12 37.5 Z" fill="${h}"/>`;
    case 'double-bun':
      return `<circle cx="17.8" cy="12.2" r="5.4" fill="${h}"/><circle cx="42.2" cy="12.2" r="5.4" fill="${h}"/>`;
    case 'side-tail':
      return `<path d="M43.2 20 Q52 23 50.2 37.5 Q45.8 40.5 43.2 35 Z" fill="${h}"/>`;
    case 'layered':
      return `<path d="M13 39 Q11.4 12.5 30 10.6 Q48.6 12.5 47 39 L41 37 L19 37 Z" fill="${h}"/>`;
    default:
      return '';
  }
}

function hairFront(c, overrideFill = null) {
  const h = overrideFill ?? `url(#${c.id}-hair)`;
  switch (c.profile.hair) {
    case 'fluffy-part':
      return `<path d="M13.6 25.5 Q12.8 10.6 28 9.8 Q44.2 9.8 46.4 25 Q42.2 17.5 26 18.6 Q18.5 19.6 13.6 25.5 Z" fill="${h}"/>`;
    case 'cozy-crop':
      return `<path d="M14 23.8 Q14.2 10.8 30 10.2 Q45.8 10.8 46 23.8 Q41.5 17.4 30 16.8 Q18.5 17.4 14 23.8 Z" fill="${h}"/>`;
    case 'swept-puff':
      return `<path d="M13.8 24.5 Q13 10.2 27.5 8.8 Q44 9.2 46.2 23.8 Q41.2 16.5 30.5 16.6 Q19.5 17.2 13.8 24.5 Z" fill="${h}"/>`;
    case 'fluffy-bob':
    case 'wavy-bob':
      return `<path d="M13.6 26 Q13.2 10.6 30 10.2 Q46.8 10.6 46.4 26 Q42 17.6 32.5 16.8 L30 14.4 L27.5 16.8 Q18 17.6 13.6 26 Z" fill="${h}"/>`;
    case 'soft-waves':
    case 'layered':
      return `<path d="M13.6 26.5 Q13 10.6 30 10.2 Q47 10.6 46.4 26.5 Q42.5 18 32.5 16.6 Q24 20 13.6 26.5 Z" fill="${h}"/>`;
    case 'double-bun':
    case 'side-tail':
    default:
      return `<path d="M14 25.2 Q13.4 11 30 10.4 Q46.6 11 46 25.2 Q41.6 17.8 30 17.2 Q18.4 17.8 14 25.2 Z" fill="${h}"/>`;
  }
}

// ---------------------------------------------------------------- Cute Plump 3D Clay Outfits

function torso(c) {
  // Soft rounded 3D clay body with plush bell-curve hem
  const shape = 'M18.4 49 Q18.4 42.4 25 42.4 L35.2 42.4 Q41.8 42.4 41.8 49 L42.8 60.2 Q42.8 63.4 39.4 63.8 Q30.1 64.8 20.8 63.8 Q17.4 63.4 17.4 60.2 Z';
  const cloth = `url(#${c.id}-cloth)`;
  // Soft 3D cast shadows: head onto collar/chest, and underside of torso onto legs
  const chinShadow = `<ellipse cx="30.1" cy="43.8" rx="7.6" ry="2.6" fill="#5e3e32" opacity="0.22"/>`;
  const hemShadow = `<path d="M17.8 59 Q30.1 63 42.4 59 L42.8 60.2 Q42.8 63.4 39.4 63.8 Q30.1 64.8 20.8 63.8 Q17.4 63.4 17.4 60.2 Z" fill="#3a2438" opacity="0.16"/>`;

  let body;
  switch (c.profile.outfit) {
    case 'hoodie-vest':
      body = `<path d="${shape}" fill="${cloth}"/>
        <path d="M23.5 43.4 Q30.1 48.2 36.7 43.4" fill="none" stroke="${c.clothDeep}" stroke-width="1.8" stroke-linecap="round"/>
        <path d="M28.2 46.2 L27.8 50.8 M32 46.2 L32.4 50.8" stroke="#faf5ee" stroke-width="1" stroke-linecap="round"/>
        <rect x="24.4" y="55" width="11.4" height="5.2" rx="2" fill="${c.clothDeep}" opacity="0.32"/>`;
      break;
    case 'cape-knit':
      body = `<path d="${shape}" fill="${cloth}"/>
        <path d="M18.6 47.2 Q30.1 53.5 41.6 47.2 L42.2 53.2 Q30.1 57.6 18 53.2 Z" fill="${c.clothLit}"/>`;
      break;
    case 'turtleneck':
      body = `<path d="${shape}" fill="${cloth}"/>
        <rect x="24.2" y="40.6" width="11.8" height="4.8" rx="2.4" fill="${c.clothShade}"/>
        <path d="M21 53 Q30.1 54.4 39.2 53 M20.4 57 Q30.1 58.4 39.8 57" fill="none" stroke="${c.clothDeep}" stroke-width="0.8" opacity="0.32"/>`;
      break;
    case 'bomber':
      body = `<path d="${shape}" fill="${cloth}"/>
        <rect x="27.2" y="42.6" width="5.8" height="21" fill="#faf4eb"/>
        <path d="M17.8 60.6 Q30.1 62.6 42.4 60.6" fill="none" stroke="${c.clothDeep}" stroke-width="2.4"/>`;
      break;
    case 'parka':
      body = `<path d="${shape}" fill="${cloth}"/>
        <rect x="24" y="41" width="12.2" height="4.2" rx="2" fill="${c.clothDeep}"/>
        <line x1="30.1" y1="45" x2="30.1" y2="63.6" stroke="${c.clothDeep}" stroke-width="1.15"/>
        <rect x="20.6" y="54.8" width="5.4" height="3.8" rx="1.2" fill="${c.clothShade}"/>
        <rect x="34.2" y="54.8" width="5.4" height="3.8" rx="1.2" fill="${c.clothShade}"/>`;
      break;
    case 'pinafore':
      body = `<path d="${shape}" fill="#faf3e8"/>
        <path d="M20.8 49.5 L39.4 49.5 L40.8 63.6 Q30.1 64.6 19.4 63.6 Z" fill="${cloth}"/>
        <path d="M23.2 49.5 L24.6 42.6 M37 49.5 L35.6 42.6" stroke="${c.clothShade}" stroke-width="2.3" stroke-linecap="round"/>
        <circle cx="23.6" cy="50.4" r="1.1" fill="#fde68a"/><circle cx="36.6" cy="50.4" r="1.1" fill="#fde68a"/>
        <rect x="25.2" y="55" width="9.8" height="4.6" rx="1.4" fill="${c.clothDeep}" opacity="0.35"/>`;
      break;
    case 'vest':
      body = `<path d="${shape}" fill="#faf3e8"/>
        <path d="M20.6 42.8 L39.6 42.8 L40.6 63.4 Q30.1 64.4 19.6 63.4 Z" fill="${cloth}"/>
        <path d="M25.6 42.4 L30.1 49.5 L34.6 42.4 Z" fill="#faf3e8"/>`;
      break;
    case 'cardigan':
      body = `<path d="${shape}" fill="${cloth}"/>
        <path d="M26 42.6 L30.1 51.8 L34.2 42.6 Z" fill="#faf5ee"/>
        <line x1="30.1" y1="51.8" x2="30.1" y2="63.6" stroke="${c.clothDeep}" stroke-width="1"/>
        <circle cx="28.4" cy="55.2" r="0.9" fill="${c.clothDeep}"/><circle cx="28.4" cy="58.8" r="0.9" fill="${c.clothDeep}"/>`;
      break;
    case 'sweater':
    default:
      body = `<path d="${shape}" fill="${cloth}"/>
        <path d="M23.8 43.2 Q30.1 47 36.4 43.2" fill="none" stroke="${c.clothDeep}" stroke-width="1.6" stroke-linecap="round"/>`;
      break;
  }

  let extra = '';
  if (c.profile.detail === 'scarf') {
    extra = `<path d="M21 42.8 Q30.1 47.8 39.2 42.8 L38.4 47.8 Q30.1 51.6 21.8 47.8 Z" fill="#f7c57c"/><path d="M33.2 46.4 L37.2 46.4 L38 56.6 L33.8 56.6 Z" fill="#e8b060"/>`;
  } else if (c.profile.detail === 'lanyard') {
    extra = `<path d="M26.2 42.6 L30.1 53 L34 42.6" fill="none" stroke="#e2e8f0" stroke-width="1.1"/><rect x="28.2" y="52.6" width="3.8" height="4.6" rx="0.8" fill="#fff"/>`;
  } else if (c.profile.detail === 'bowtie') {
    extra = `<g transform="translate(30.1 45.2)"><path d="M0 0 L-3.6 -2 L-3.6 2 Z M0 0 L3.6 -2 L3.6 2 Z" fill="#e07a5f"/><circle r="1.1" fill="#c85d44"/></g>`;
  } else if (c.profile.detail === 'necklace') {
    extra = `<path d="M24.8 43.6 Q30.1 48.2 35.4 43.6" fill="none" stroke="#eab308" stroke-width="1.1"/><circle cx="30.1" cy="46.8" r="1.4" fill="#eab308"/>`;
  }

  return `${body}${hemShadow}${extra}${chinShadow}`;
}

function arm(side, c) {
  const left = side === 'l';
  const x = left ? 16.4 : 43.8;
  const rotate = left ? 14 : -13;
  const hx = left ? 14.1 : 46.0;
  const hy = left ? 57.6 : 57.2;
  const sleeve = (c.profile.outfit === 'pinafore' || c.profile.outfit === 'vest')
    ? '#faf3e8'
    : (left ? `url(#${c.id}-sleeve)` : c.clothShade);
  return `
    <rect x="${x - 3.2}" y="44.8" width="6.4" height="12.4" rx="3.2" fill="${sleeve}" transform="rotate(${rotate} ${x} 45.8)"/>
    <circle cx="${hx}" cy="${hy}" r="2.9" fill="${left ? `url(#${c.id}-skin)` : `url(#${c.id}-skin-far)`}"/>`;
}

function boot(cx, baseY, far) {
  const upper = far ? '#8a6f5e' : '#a88974';
  const sole = far ? '#ded3c5' : '#f2e9dc';
  return `
    <path d="M${cx - 4.8} ${baseY} Q${cx - 4.8} ${baseY - 4.2} ${cx + 0.3} ${baseY - 4.2} Q${cx + 5.4} ${baseY - 4.2} ${cx + 5.4} ${baseY} Z" fill="${upper}"/>
    <rect x="${cx - 4.9}" y="${baseY - 0.6}" width="10.4" height="1.6" rx="0.8" fill="${sole}"/>`;
}

// ---------------------------------------------------------------- Cute 3D Matte Accessories

function headAccessory(c) {
  switch (c.profile.acc) {
    case 'glasses-gold':
      return `<g fill="none" stroke="#b4833e" stroke-width="1.2">
        <rect x="19.8" y="25.2" width="8.6" height="5.8" rx="1.8"/>
        <rect x="31.8" y="25.2" width="8.4" height="5.8" rx="1.8"/>
        <path d="M28.4 28 L31.8 28"/>
      </g>`;
    case 'glasses-oval':
      return `<g fill="none" stroke="#8a6552" stroke-width="1.2">
        <circle cx="24.2" cy="28.2" r="4.3"/><circle cx="36.2" cy="28.1" r="4.2"/>
        <path d="M28.5 28.1 L32.0 28.1"/>
      </g>`;
    case 'beret':
      return `<path d="M12.6 19.6 Q12 8.8 29.4 8 Q46 8.5 47 18.8 Q31.5 15.2 12.6 19.6 Z" fill="#4f8c85"/>
        <path d="M29.4 8 L30.6 5.8" stroke="#396b65" stroke-width="1.6" stroke-linecap="round"/>`;
    case 'beanie':
      return `<path d="M13.6 21.4 Q14 7.8 30.1 7.8 Q46.2 7.8 46.6 21.4 Z" fill="#dc7a58"/>
        <rect x="12.8" y="17.8" width="34.6" height="4.8" rx="2.4" fill="#c15e3e"/>
        <circle cx="30.1" cy="6.8" r="3.6" fill="#fce4c8"/>`;
    case 'cap':
      return `<path d="M13.8 20 Q14.6 8.8 30.1 8.8 Q45.6 8.8 46.4 20 Z" fill="#5e8f6b"/>
        <path d="M28.5 18.6 L50.5 20.2 Q50.5 22.8 43.2 22.6 L28.5 21.4 Z" fill="#497555"/>`;
    case 'headset':
      return `<path d="M12.6 28 Q12.6 8.4 30.1 8.4 Q47.6 8.4 47.6 28" fill="none" stroke="#64748b" stroke-width="2.5"/>
        <rect x="9.8" y="23.8" width="5.2" height="9" rx="2.6" fill="#7c8ea3"/>
        <rect x="45.2" y="23.8" width="5" height="8.8" rx="2.5" fill="#64748b"/>`;
    case 'ribbon':
      return `<g transform="translate(41.5 13) rotate(16)">
        <path d="M0 0 L-6.2 -4.2 L-6.2 4.2 Z M0 0 L6.2 -4.2 L6.2 4.2 Z" fill="#f2809c"/>
        <circle r="1.9" fill="#d95c7c"/>
      </g>`;
    default:
      return '';
  }
}

function heldProp(c) {
  switch (c.profile.acc) {
    case 'clipboard':
      return `<g class="prop"><rect x="42.4" y="50" width="8.4" height="10.8" rx="1.4" fill="#ebd2ab"/>
        <rect x="44.8" y="48.8" width="3.6" height="2.2" rx="0.7" fill="#b4833e"/>
        <path d="M44 53.6 H49.2 M44 55.8 H49.2 M44 58 H47.4" stroke="#a88a64" stroke-width="0.75"/></g>`;
    case 'loupe':
      return `<g class="prop"><path d="M46.8 59 L49.6 63.4" stroke="#9a7250" stroke-width="2.2" stroke-linecap="round"/>
        <circle cx="45.6" cy="56" r="3.8" fill="#d8effa" stroke="#7c8ea3" stroke-width="1.2"/></g>`;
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
