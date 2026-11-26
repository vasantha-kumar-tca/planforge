// Layout behaviour of the board shell, independent of the data:
// - the talk panel: a resizable column on desktop, a slide-over drawer on tablet and phone;
// - the theme toggle (system → light → dark);
// - the phone menu that reveals session and replay controls.
const DrawerQuery = window.matchMedia('(max-width: 1199px)');
const TalkWidth = { min: 340, max: 900, step: 24, storageKey: 'board:talk-width' };
const ThemeCycle = ['system', 'light', 'dark'];
const ThemeIcons = { system: '🌓', light: '☀️', dark: '🌙' };

const $ = (id) => document.getElementById(id);

export function initShell() {
  restoreTalkWidth();
  wireTalkPanel();
  wireResizer();
  wireTheme();
  wireMenu();
}

// ---------------------------------------------------------------- Talk panel

function wireTalkPanel() {
  $('talk-toggle').addEventListener('click', () => {
    const hidden = document.body.classList.toggle('talk-hidden');
    $('talk-toggle').setAttribute('aria-pressed', String(!hidden));
  });
  $('talk-toggle').setAttribute('aria-pressed', 'true');
  $('talk-fab').addEventListener('click', openDrawer);
  $('talk-close').addEventListener('click', closeDrawer);
  $('scrim').addEventListener('click', () => {
    closeDrawer();
    closeMenu();
  });
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && document.body.classList.contains('talk-open')) closeDrawer();
  });
  DrawerQuery.addEventListener('change', () => {
    closeDrawer();
    closeMenu();
  });
}

export function openDrawer() {
  if (!DrawerQuery.matches) {
    document.body.classList.remove('talk-hidden');
    return;
  }
  document.body.classList.add('talk-open');
  $('scrim').hidden = false;
  setTimeout(() => $('talk-input').focus({ preventScroll: true }), 320);
}

function closeDrawer() {
  if (!document.body.classList.contains('talk-open')) return;
  document.body.classList.remove('talk-open');
  $('scrim').hidden = !document.body.classList.contains('controls-open');
  $('talk-fab').focus({ preventScroll: true });
}

/** Mirrors the lead's face and online state on the floating button. */
export function updateFab({ avatarHtml, color, running }) {
  if (avatarHtml !== undefined) {
    $('talk-fab-avatar').innerHTML = avatarHtml;
    $('talk-fab-avatar').style.setProperty('--c', color);
  }
  if (running !== undefined) $('talk-fab').classList.toggle('running', running);
}

// ---------------------------------------------------------------- Resizer (desktop only)

function wireResizer() {
  const resizer = $('talk-resizer');
  resizer.addEventListener('pointerdown', (event) => {
    resizer.setPointerCapture(event.pointerId);
    resizer.classList.add('dragging');
    document.body.style.userSelect = 'none';
  });
  resizer.addEventListener('pointermove', (event) => {
    if (!resizer.classList.contains('dragging')) return;
    setTalkWidth(window.innerWidth - event.clientX);
  });
  const stop = () => {
    resizer.classList.remove('dragging');
    document.body.style.userSelect = '';
  };
  resizer.addEventListener('pointerup', stop);
  resizer.addEventListener('pointercancel', stop);
  resizer.addEventListener('keydown', (event) => {
    const current = parseInt(getComputedStyle(document.documentElement).getPropertyValue('--talk-width'), 10) || 480;
    if (event.key === 'ArrowLeft') setTalkWidth(current + TalkWidth.step);
    if (event.key === 'ArrowRight') setTalkWidth(current - TalkWidth.step);
  });
}

function setTalkWidth(width) {
  const clamped = Math.round(Math.min(TalkWidth.max, Math.max(TalkWidth.min, width)));
  document.documentElement.style.setProperty('--talk-width', `${clamped}px`);
  try { localStorage.setItem(TalkWidth.storageKey, String(clamped)); } catch { /* storage unavailable */ }
}

function restoreTalkWidth() {
  try {
    const saved = Number(localStorage.getItem(TalkWidth.storageKey));
    if (saved) document.documentElement.style.setProperty('--talk-width', `${saved}px`);
  } catch { /* storage unavailable */ }
}

// ---------------------------------------------------------------- Theme

function wireTheme() {
  const button = $('theme-button');
  const apply = (theme) => {
    if (theme === 'system') delete document.documentElement.dataset.theme;
    else document.documentElement.dataset.theme = theme;
    button.textContent = ThemeIcons[theme];
    button.title = `Theme: ${theme}`;
  };
  let current = document.documentElement.dataset.theme ?? 'system';
  apply(current);
  button.addEventListener('click', () => {
    current = ThemeCycle[(ThemeCycle.indexOf(current) + 1) % ThemeCycle.length];
    apply(current);
    try {
      if (current === 'system') localStorage.removeItem('board:theme');
      else localStorage.setItem('board:theme', current);
    } catch { /* storage unavailable */ }
  });
}

// ---------------------------------------------------------------- Phone menu

function wireMenu() {
  $('menu-button').addEventListener('click', () => {
    const open = document.body.classList.toggle('controls-open');
    $('menu-button').setAttribute('aria-expanded', String(open));
    $('scrim').hidden = !open && !document.body.classList.contains('talk-open');
  });
}

function closeMenu() {
  document.body.classList.remove('controls-open');
  $('menu-button').setAttribute('aria-expanded', 'false');
}
