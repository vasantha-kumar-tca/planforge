// Biscuit, the office cat: a matte 3D-sculpted orange tabby figurine with a pink collar and
// golden bell, matching the non-reflective matte 3D style of the team. One SVG holds four poses,
// switched by CSS classes on the token: sitting (default), four-legged walking (.walking),
// loaf (.loafing) and lying down (.napping).

const ink = '#332538';
const fur = '#efa04c';
const furLit = '#f7b66b';
const furShade = '#d67e2c';
const furFar = '#c97124';
const furLight = '#fae0bc';
const furLightFar = '#e8c598';
const stripe = '#c4681c';
const pink = '#f598b0';

export const CatName = 'office-cat';
export const catPersona = { nickname: 'Biscuit', color: '#f59e0b' };

const GradientPrefix = 'biscuitMatte';

function gradientPaint(gid) {
  return { fur: `url(#${gid}-fur)`, furFar: `url(#${gid}-furfar)` };
}

export function catSvg() {
  const gid = GradientPrefix;
  const paint = gradientPaint(gid);
  return `
    <svg class="char cat-art" viewBox="0 0 64 46" aria-hidden="true">
      <defs>
        <linearGradient id="${gid}-fur" x1="0" y1="0" x2="1" y2="0.25">
          <stop offset="0" stop-color="${furLit}"/>
          <stop offset="0.56" stop-color="${fur}"/>
          <stop offset="1" stop-color="${furShade}"/>
        </linearGradient>
        <linearGradient id="${gid}-furfar" x1="0" y1="0" x2="1" y2="0.25">
          <stop offset="0" stop-color="${fur}"/>
          <stop offset="1" stop-color="${furFar}"/>
        </linearGradient>
      </defs>
      <g class="figure">
        <g class="cat-pose pose-sit">${sitting(paint)}</g>
        <g class="cat-pose pose-walk">${walking(paint)}</g>
        <g class="cat-pose pose-loaf">${loaf(paint)}</g>
        <g class="cat-pose pose-lie">${lying(paint)}</g>
      </g>
    </svg>`;
}

// ---------------------------------------------------------------- Poses

function sitting(paint) {
  return `
    <path class="tail" d="M42 41 Q54 40 54 30 Q54 24 49.6 24.6" fill="none" stroke="${furShade}" stroke-width="4.8" stroke-linecap="round"/>
    <ellipse cx="32" cy="34" rx="12.6" ry="10" fill="${paint.fur}"/>
    <ellipse cx="32" cy="36.4" rx="7" ry="6.4" fill="${furLight}"/>
    <path d="M21.6 30 Q23 33 22 36 M42.4 30 Q41 33 42 36" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    ${paw(27.2, 43.2)}${paw(36.8, 42.8)}
    ${collar(32, 26.4, 9.4)}
    ${head(paint, 32, 16.6)}`;
}

function walking(paint) {
  return `
    <g class="walk-tail">
      <path d="M16 28 Q7 25 6.5 16.5 Q6.2 11.5 10.5 11.5" fill="none" stroke="${furShade}" stroke-width="4.2" stroke-linecap="round"/>
    </g>
    <g class="cat-leg leg-rh">${walkLeg(paint, 18.5, 33.2, { far: true, hind: true })}</g>
    <g class="cat-leg leg-rf">${walkLeg(paint, 38.5, 33.2, { far: true, hind: false })}</g>
    <g class="walk-torso">
      <ellipse cx="28.5" cy="30.2" rx="14.5" ry="7.4" fill="${paint.fur}"/>
      <path d="M18.5 34.4 Q28.5 38.6 38.5 34.4 Q28.5 36.2 18.5 34.4 Z" fill="${furLight}"/>
      <path d="M22.5 23.6 Q24 26.8 23 29.2 M27.5 23.1 Q29 26.5 28 29 M32.5 23.4 Q34 26.6 33 29" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    </g>
    <g class="cat-leg leg-lh">${walkLeg(paint, 22, 33.6, { far: false, hind: true })}</g>
    <g class="cat-leg leg-lf">${walkLeg(paint, 35.2, 33.6, { far: false, hind: false })}</g>
    <g class="walk-head">
      ${collar(42.5, 27.6, 7.2, 18)}
      ${head(paint, 46, 18.5)}
    </g>`;
}

function loaf(paint) {
  return `
    <path class="tail" d="M46 41 Q50 44.4 40 44.6 L26 44.6" fill="none" stroke="${furShade}" stroke-width="4.2" stroke-linecap="round"/>
    <rect x="16" y="27" width="32" height="17" rx="8.5" fill="${paint.fur}"/>
    <path d="M21 30 Q22.4 33 21.4 36 M43 30 Q41.6 33 42.6 36 M32 28 L32 31" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    <ellipse cx="27.6" cy="43.4" rx="3" ry="1.6" fill="${furLight}"/><ellipse cx="36.4" cy="43.4" rx="3" ry="1.6" fill="${furLight}"/>
    ${collar(32, 27.6, 8.6)}
    ${head(paint, 32, 19.6, { content: true })}`;
}

function lying(paint) {
  return `
    <path class="tail" d="M50 38 Q60 36 58 28 Q57 24 53 25.6" fill="none" stroke="${furShade}" stroke-width="4.2" stroke-linecap="round"/>
    <ellipse cx="49" cy="40.6" rx="4.6" ry="2.6" fill="${paint.fur}"/>
    <ellipse cx="36" cy="36" rx="17" ry="8" fill="${paint.fur}"/>
    <path d="M24 37.6 Q36 44 48 37.6 Q36 41 24 37.6 Z" fill="${furLight}"/>
    <path d="M32 28.6 Q33.6 31.6 32.6 34 M38 28.4 Q39.6 31.4 38.6 33.8 M44 29.6 Q45.4 32.2 44.4 34.4" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    <g>${pawWithBeans(9.6, 41.2)}${pawWithBeans(15.6, 42.6)}</g>
    ${collar(20.6, 33.4, 7.4, -18)}
    <g transform="rotate(-14 17 28)">${head(paint, 17, 27.4, { asleep: true })}</g>`;
}

// ---------------------------------------------------------------- Parts

function head(paint, cx, cy, { asleep = false, content = false } = {}) {
  const ears = `
    <path d="M${cx - 12.4} ${cy - 5} Q${cx - 12.4} ${cy - 14.8} ${cx - 10.2} ${cy - 15.2} Q${cx - 7.4} ${cy - 13.4} ${cx - 4.4} ${cy - 9.4} Z" fill="${paint.fur}"/>
    <path d="M${cx - 10.4} ${cy - 8} Q${cx - 10.4} ${cy - 12.4} ${cx - 9.4} ${cy - 12.4} Q${cx - 8} ${cy - 11.2} ${cx - 6.8} ${cy - 9.2} Z" fill="${pink}"/>
    <path d="M${cx + 12.4} ${cy - 5} Q${cx + 12.4} ${cy - 14.8} ${cx + 10.2} ${cy - 15.2} Q${cx + 7.4} ${cy - 13.4} ${cx + 4.4} ${cy - 9.4} Z" fill="${furShade}"/>
    <path d="M${cx + 10.4} ${cy - 8} Q${cx + 10.4} ${cy - 12.4} ${cx + 9.4} ${cy - 12.4} Q${cx + 8} ${cy - 11.2} ${cx + 6.8} ${cy - 9.2} Z" fill="${pink}"/>`;
  const eyes = asleep
    ? `<g fill="none" stroke="${ink}" stroke-width="1.4" stroke-linecap="round"><path d="M${cx - 8} ${cy + 0.6} Q${cx - 5.6} ${cy + 2.6} ${cx - 3.2} ${cy + 0.6}"/><path d="M${cx + 3.2} ${cy + 0.6} Q${cx + 5.6} ${cy + 2.6} ${cx + 8} ${cy + 0.6}"/></g>`
    : `<g class="eyes-open"${content ? ' transform-origin="center"' : ''}>
        <ellipse class="eye" cx="${cx - 5.6}" cy="${cy}" rx="${content ? 2.1 : 2.3}" ry="${content ? 2.0 : 2.6}" fill="${ink}"/>
        <ellipse class="eye" cx="${cx + 5.6}" cy="${cy}" rx="${content ? 2.1 : 2.3}" ry="${content ? 2.0 : 2.6}" fill="${ink}"/>
      </g>
      <g class="eyes-happy" fill="none" stroke="${ink}" stroke-width="1.45" stroke-linecap="round">
        <path d="M${cx - 8.2} ${cy + 1} Q${cx - 5.6} ${cy - 2.2} ${cx - 3} ${cy + 1}"/><path d="M${cx + 3} ${cy + 1} Q${cx + 5.6} ${cy - 2.2} ${cx + 8.2} ${cy + 1}"/>
      </g>`;
  return `
    ${ears}
    <ellipse cx="${cx}" cy="${cy}" rx="14" ry="11.4" fill="${paint.fur}"/>
    <path d="M${cx - 3} ${cy - 10.4} L${cx - 2.4} ${cy - 7} M${cx} ${cy - 11} L${cx} ${cy - 7.4} M${cx + 3} ${cy - 10.4} L${cx + 2.4} ${cy - 7}" stroke="${stripe}" stroke-width="1.3" stroke-linecap="round"/>
    <ellipse cx="${cx}" cy="${cy + 4.6}" rx="6.6" ry="4.4" fill="${furLight}"/>
    ${eyes}
    <ellipse cx="${cx - 9.6}" cy="${cy + 4.2}" rx="2.4" ry="1.3" fill="#e87990" opacity="0.4"/>
    <ellipse cx="${cx + 9.6}" cy="${cy + 4.2}" rx="2.4" ry="1.3" fill="#e87990" opacity="0.4"/>
    <polygon points="${cx - 1.6},${cy + 3} ${cx + 1.6},${cy + 3} ${cx},${cy + 5}" fill="#e87990"/>
    <path d="M${cx - 2.2} ${cy + 6.2} Q${cx - 1.1} ${cy + 7.4} ${cx} ${cy + 6.2} Q${cx + 1.1} ${cy + 7.4} ${cx + 2.2} ${cy + 6.2}" stroke="${ink}" stroke-width="0.9" fill="none" stroke-linecap="round"/>
    <path d="M${cx - 7} ${cy + 4.4} L${cx - 13.4} ${cy + 3.4} M${cx - 7} ${cy + 5.8} L${cx - 13.2} ${cy + 6.6} M${cx + 7} ${cy + 4.4} L${cx + 13.4} ${cy + 3.4} M${cx + 7} ${cy + 5.8} L${cx + 13.2} ${cy + 6.6}" stroke="${ink}" stroke-width="0.55" stroke-linecap="round" opacity="0.55"/>`;
}

function collar(cx, cy, halfWidth, rotate = 0) {
  return `
    <g transform="rotate(${rotate} ${cx} ${cy})">
      <path d="M${cx - halfWidth} ${cy - 1.2} Q${cx} ${cy + 2.6} ${cx + halfWidth} ${cy - 1.2} L${cx + halfWidth} ${cy + 1.2} Q${cx} ${cy + 5} ${cx - halfWidth} ${cy + 1.2} Z" fill="#f05d7e"/>
      <circle cx="${cx}" cy="${cy + 4.4}" r="2.1" fill="#eab308"/>
      <path d="M${cx - 1.2} ${cy + 4.6} L${cx + 1.2} ${cy + 4.6}" stroke="${ink}" stroke-width="0.55"/>
    </g>`;
}

function paw(cx, cy) {
  return `<ellipse cx="${cx}" cy="${cy}" rx="3.5" ry="2.1" fill="${furLight}"/>
    <path d="M${cx - 1} ${cy - 0.8} L${cx - 1} ${cy + 0.4} M${cx + 1} ${cy - 0.8} L${cx + 1} ${cy + 0.4}" stroke="${ink}" stroke-width="0.5" opacity="0.4"/>`;
}

function pawWithBeans(cx, cy) {
  return `<ellipse cx="${cx}" cy="${cy}" rx="3.4" ry="2.8" fill="${furLight}"/>
    <ellipse cx="${cx + 0.4}" cy="${cy + 0.6}" rx="1.4" ry="1.1" fill="${pink}"/>
    <circle cx="${cx - 1.6}" cy="${cy - 1.2}" r="0.6" fill="${pink}"/><circle cx="${cx}" cy="${cy - 1.7}" r="0.6" fill="${pink}"/><circle cx="${cx + 1.7}" cy="${cy - 1.1}" r="0.6" fill="${pink}"/>`;
}

function walkLeg(paint, x, y, { far = false, hind = false } = {}) {
  const pawFill = far ? furLightFar : furLight;
  const shaft = hind
    ? `M${x - 2.4} ${y} Q${x - 3.3} ${y + 4.4} ${x - 2} ${y + 9} L${x + 1.9} ${y + 9} Q${x + 1.6} ${y + 4.4} ${x + 2.5} ${y} Z`
    : `M${x - 2.1} ${y} Q${x - 2.2} ${y + 4.5} ${x - 1.7} ${y + 9} L${x + 1.9} ${y + 9} Q${x + 2.2} ${y + 4.5} ${x + 2.1} ${y} Z`;
  return `
    <path d="${shaft}" fill="${far ? paint.furFar : paint.fur}"/>
    <ellipse cx="${x + 0.7}" cy="${y + 9.4}" rx="3" ry="1.75" fill="${pawFill}"/>
    <path d="M${x + 1.4} ${y + 8.8} L${x + 1.4} ${y + 10.1}" stroke="${ink}" stroke-width="0.5" opacity="0.45"/>`;
}
