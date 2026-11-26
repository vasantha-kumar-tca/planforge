// Biscuit, the office cat: a chubby orange tabby with a pink collar and a golden bell, drawn in
// the same outlined style as the team. One SVG holds three poses, switched by CSS classes on the
// token: sitting (default, also used while trotting), loaf (.loafing) and lying down (.napping).

const ink = '#3d2b3f';
const outline = `stroke="${ink}" stroke-width="1.1" stroke-linejoin="round" stroke-linecap="round"`;
const fur = '#f7a64f';
const furLight = '#ffe0b2';
const stripe = '#dc7a26';
const pink = '#ff9eb7';

export const CatName = 'office-cat';
export const catPersona = { nickname: 'Biscuit', color: '#f59e0b' };

export function catSvg() {
  return `
    <svg class="char cat-art" viewBox="0 0 64 46" aria-hidden="true">
      <g class="figure">
        <g class="cat-pose pose-sit">${sitting()}</g>
        <g class="cat-pose pose-loaf">${loaf()}</g>
        <g class="cat-pose pose-lie">${lying()}</g>
      </g>
    </svg>`;
}

// ---------------------------------------------------------------- Poses

function sitting() {
  return `
    <path class="tail" d="M42 41 Q54 40 54 30 Q54 24 49.6 24.6" fill="none" stroke="${ink}" stroke-width="6" stroke-linecap="round"/>
    <path class="tail" d="M42 41 Q54 40 54 30 Q54 24 49.6 24.6" fill="none" stroke="${fur}" stroke-width="4" stroke-linecap="round"/>
    <ellipse cx="32" cy="34" rx="12.6" ry="10" fill="${fur}" ${outline}/>
    <ellipse cx="32" cy="36.4" rx="7" ry="6.6" fill="${furLight}"/>
    <path d="M21.6 30 Q23 33 22 36 M42.4 30 Q41 33 42 36" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    ${paw(27.4, 43)}${paw(36.6, 43)}
    ${collar(32, 26.4, 9.6)}
    ${head(32, 16.6)}`;
}

function loaf() {
  return `
    <path class="tail" d="M46 41 Q50 44.4 40 44.6 L26 44.6" fill="none" stroke="${ink}" stroke-width="5.4" stroke-linecap="round"/>
    <path class="tail" d="M46 41 Q50 44.4 40 44.6 L26 44.6" fill="none" stroke="${fur}" stroke-width="3.4" stroke-linecap="round"/>
    <rect x="16" y="27" width="32" height="17" rx="8.5" fill="${fur}" ${outline}/>
    <path d="M21 30 Q22.4 33 21.4 36 M43 30 Q41.6 33 42.6 36 M32 28 L32 31" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    <ellipse cx="27.6" cy="43.4" rx="3" ry="1.6" fill="${furLight}" ${outline}/><ellipse cx="36.4" cy="43.4" rx="3" ry="1.6" fill="${furLight}" ${outline}/>
    ${collar(32, 27.6, 8.8)}
    ${head(32, 19.6, { content: true })}`;
}

function lying() {
  return `
    <path class="tail" d="M50 38 Q60 36 58 28 Q57 24 53 25.6" fill="none" stroke="${ink}" stroke-width="5.4" stroke-linecap="round"/>
    <path class="tail" d="M50 38 Q60 36 58 28 Q57 24 53 25.6" fill="none" stroke="${fur}" stroke-width="3.4" stroke-linecap="round"/>
    <ellipse cx="49" cy="40.6" rx="4.6" ry="2.6" fill="${fur}" ${outline}/>
    <ellipse cx="36" cy="36" rx="17" ry="8" fill="${fur}" ${outline}/>
    <path d="M24 37.6 Q36 44 48 37.6 Q36 41 24 37.6 Z" fill="${furLight}"/>
    <path d="M32 28.6 Q33.6 31.6 32.6 34 M38 28.4 Q39.6 31.4 38.6 33.8 M44 29.6 Q45.4 32.2 44.4 34.4" stroke="${stripe}" stroke-width="1.4" fill="none" stroke-linecap="round"/>
    <g>${pawWithBeans(9.6, 41.2)}${pawWithBeans(15.6, 42.6)}</g>
    ${collar(20.6, 33.4, 7.6, -18)}
    <g transform="rotate(-14 17 28)">${head(17, 27.4, { asleep: true })}</g>`;
}

// ---------------------------------------------------------------- Parts

function head(cx, cy, { asleep = false, content = false } = {}) {
  const ears = `
    <path d="M${cx - 12.6} ${cy - 5} Q${cx - 12.6} ${cy - 15} ${cx - 10.4} ${cy - 15.4} Q${cx - 7.6} ${cy - 13.6} ${cx - 4.6} ${cy - 9.6} Z" fill="${fur}" ${outline}/>
    <path d="M${cx - 10.6} ${cy - 8} Q${cx - 10.6} ${cy - 12.6} ${cx - 9.6} ${cy - 12.6} Q${cx - 8} ${cy - 11.4} ${cx - 6.8} ${cy - 9.4} Z" fill="${pink}"/>
    <path d="M${cx + 12.6} ${cy - 5} Q${cx + 12.6} ${cy - 15} ${cx + 10.4} ${cy - 15.4} Q${cx + 7.6} ${cy - 13.6} ${cx + 4.6} ${cy - 9.6} Z" fill="${fur}" ${outline}/>
    <path d="M${cx + 10.6} ${cy - 8} Q${cx + 10.6} ${cy - 12.6} ${cx + 9.6} ${cy - 12.6} Q${cx + 8} ${cy - 11.4} ${cx + 6.8} ${cy - 9.4} Z" fill="${pink}"/>`;
  const eyes = asleep
    ? `<g fill="none" stroke="${ink}" stroke-width="1.4" stroke-linecap="round"><path d="M${cx - 8} ${cy + 0.6} Q${cx - 5.6} ${cy + 2.6} ${cx - 3.2} ${cy + 0.6}"/><path d="M${cx + 3.2} ${cy + 0.6} Q${cx + 5.6} ${cy + 2.6} ${cx + 8} ${cy + 0.6}"/></g>`
    : `<g class="eyes-open"${content ? ' transform-origin="center"' : ''}>
        <ellipse class="eye" cx="${cx - 5.6}" cy="${cy}" rx="${content ? 2.6 : 3}" ry="${content ? 2.4 : 3.5}" fill="${ink}"/>
        <ellipse class="eye" cx="${cx + 5.6}" cy="${cy}" rx="${content ? 2.6 : 3}" ry="${content ? 2.4 : 3.5}" fill="${ink}"/>
        <circle cx="${cx - 4.5}" cy="${cy - 1.3}" r="1.2" fill="#fff"/><circle cx="${cx + 6.7}" cy="${cy - 1.3}" r="1.2" fill="#fff"/>
        <circle cx="${cx - 6.4}" cy="${cy + 1.4}" r="0.55" fill="#fff"/><circle cx="${cx + 4.8}" cy="${cy + 1.4}" r="0.55" fill="#fff"/>
      </g>
      <g class="eyes-happy" fill="none" stroke="${ink}" stroke-width="1.4" stroke-linecap="round">
        <path d="M${cx - 8.2} ${cy + 1} Q${cx - 5.6} ${cy - 2.2} ${cx - 3} ${cy + 1}"/><path d="M${cx + 3} ${cy + 1} Q${cx + 5.6} ${cy - 2.2} ${cx + 8.2} ${cy + 1}"/>
      </g>`;
  return `
    ${ears}
    <ellipse cx="${cx}" cy="${cy}" rx="14" ry="11.4" fill="${fur}" ${outline}/>
    <path d="M${cx - 3} ${cy - 10.4} L${cx - 2.4} ${cy - 7} M${cx} ${cy - 11} L${cx} ${cy - 7.4} M${cx + 3} ${cy - 10.4} L${cx + 2.4} ${cy - 7}" stroke="${stripe}" stroke-width="1.3" stroke-linecap="round"/>
    <ellipse cx="${cx}" cy="${cy + 4.6}" rx="6.6" ry="4.4" fill="${furLight}"/>
    ${eyes}
    <ellipse cx="${cx - 9.6}" cy="${cy + 4.2}" rx="2.6" ry="1.5" fill="#ff8fab" opacity="0.55"/>
    <ellipse cx="${cx + 9.6}" cy="${cy + 4.2}" rx="2.6" ry="1.5" fill="#ff8fab" opacity="0.55"/>
    <path d="M${cx} ${cy + 5.4} C${cx - 0.6} ${cy + 4.8} ${cx - 2.2} ${cy + 3.4} ${cx - 1.2} ${cy + 2.8} C${cx - 0.6} ${cy + 2.4} ${cx} ${cy + 3} ${cx} ${cy + 3.4} C${cx} ${cy + 3} ${cx + 0.6} ${cy + 2.4} ${cx + 1.2} ${cy + 2.8} C${cx + 2.2} ${cy + 3.4} ${cx + 0.6} ${cy + 4.8} ${cx} ${cy + 5.4} Z" fill="#f472b6"/>
    <path d="M${cx - 2.2} ${cy + 6.2} Q${cx - 1.1} ${cy + 7.6} ${cx} ${cy + 6.2} Q${cx + 1.1} ${cy + 7.6} ${cx + 2.2} ${cy + 6.2}" stroke="${ink}" stroke-width="0.9" fill="none" stroke-linecap="round"/>
    <path d="M${cx - 7} ${cy + 4.4} L${cx - 13.4} ${cy + 3.4} M${cx - 7} ${cy + 5.8} L${cx - 13.2} ${cy + 6.6} M${cx + 7} ${cy + 4.4} L${cx + 13.4} ${cy + 3.4} M${cx + 7} ${cy + 5.8} L${cx + 13.2} ${cy + 6.6}" stroke="${ink}" stroke-width="0.55" stroke-linecap="round" opacity="0.6"/>`;
}

function collar(cx, cy, halfWidth, rotate = 0) {
  return `
    <g transform="rotate(${rotate} ${cx} ${cy})">
      <path d="M${cx - halfWidth} ${cy - 1.2} Q${cx} ${cy + 2.6} ${cx + halfWidth} ${cy - 1.2} L${cx + halfWidth} ${cy + 1} Q${cx} ${cy + 4.8} ${cx - halfWidth} ${cy + 1} Z" fill="#ff6f91" ${outline}/>
      <circle cx="${cx}" cy="${cy + 4.4}" r="2.1" fill="#fcd34d" ${outline}/>
      <path d="M${cx - 1.2} ${cy + 4.6} L${cx + 1.2} ${cy + 4.6}" stroke="${ink}" stroke-width="0.6"/>
      <circle cx="${cx - 0.7}" cy="${cy + 3.6}" r="0.5" fill="#fff"/>
    </g>`;
}

function paw(cx, cy) {
  return `<ellipse cx="${cx}" cy="${cy}" rx="3.5" ry="2.2" fill="${furLight}" ${outline}/>
    <path d="M${cx - 1} ${cy - 1} L${cx - 1} ${cy + 0.4} M${cx + 1} ${cy - 1} L${cx + 1} ${cy + 0.4}" stroke="${ink}" stroke-width="0.5" opacity="0.5"/>`;
}

/** A paw seen from below, with pink toe beans. */
function pawWithBeans(cx, cy) {
  return `<ellipse cx="${cx}" cy="${cy}" rx="3.4" ry="2.8" fill="${furLight}" ${outline}/>
    <ellipse cx="${cx + 0.4}" cy="${cy + 0.6}" rx="1.4" ry="1.1" fill="${pink}"/>
    <circle cx="${cx - 1.6}" cy="${cy - 1.2}" r="0.6" fill="${pink}"/><circle cx="${cx}" cy="${cy - 1.7}" r="0.6" fill="${pink}"/><circle cx="${cx + 1.7}" cy="${cy - 1.1}" r="0.6" fill="${pink}"/>`;
}
