// Office floor: a little top-down office that comes alive.
// - Busy agents work at their desks (sitting on their chair); briefs and reports happen in the
//   lead's office; the lead waves at the door when waiting for you.
// - Idle agents roam freely: they wander between the lounge, the coffee machine, the bookshelf
//   and the whiteboard, and pop little emotes.
// - Cursor play: eyes follow the cursor, curious idle agents walk over to it, hovering makes them
//   happy, a click gets a greeting with hearts, a double-click opens their terminal.
// The DOM is kept between updates so movement animates; the layout is generic (see roster seats).
import { characterSvg } from '../character.js';
import { hashOf } from '../persona-generator.js';
import { escapeHtml, shorten, timeOfDay, toolIcon } from '../util.js';

const BriefingWindowMs = 20_000;
const ReportingWindowMs = 15_000;
const AlarmWindowMs = 90_000;
const MinimumDesks = 6;
const WalkSpeedPercentPerSecond = 7;
const CursorAttentionMs = 4000;
const RoamTickMs = 700;

// Positions are percentages of the floor (x, y). Tokens stand with their feet on these spots.
const fixedSpots = { main: [13, 26], whiteboard: [38, 27], review: [86, 66] };
const officeVisitorSpots = [[21, 16], [21, 33], [6, 36]];
const leadDoorSpot = [24, 41];
const openOffice = { left: 1, top: 45, width: 71, height: 53 };
const roamZones = [
  { x: [58, 94], y: [14, 38], weight: 4 },   // lounge
  { x: [6, 66], y: [74, 80], weight: 3 },    // open-office aisle
  { x: [6, 66], y: [55, 59], weight: 2 },    // front of the open office
  { x: [30, 50], y: [31, 40], weight: 1 },   // whiteboard room
  { x: [77, 95], y: [76, 93], weight: 1 },   // review corner
];
const pointsOfInterest = [
  { at: [57, 33], emote: '☕', text: 'Coffee time!' },
  { at: [69, 35], emote: '😌', text: 'Comfy sofa…' },
  { at: [80, 35], emote: '🎮', text: 'One more level.' },
  { at: [88, 33], emote: '🍩', text: 'Donut break!' },
  { at: [66, 52], emote: '📖', text: 'Reading the docs, for fun.' },
  { at: [66, 86], emote: '💧', text: 'Hydrating.' },
  { at: [42, 31], emote: '✏️', text: 'Doodling on the whiteboard.' },
];
const greetings = ['Hi boss! 👋', 'Need anything?', 'Hehe, hello!', "I'm on it! ✨", 'You found me!', 'Coffee? ☕', '*happy wiggle*', 'Ready for a ticket!'];
const ambientEmotes = ['♪', '✨', '💭', '☕', '😊', '💡', '🌱', '♥'];

const roamers = new Map(); // agent name -> { x, y, nextMoveAt, curious }
const cursor = { x: 0, y: 0, at: 0, inside: false };
let floorEl = null;
let roamTimer = null;

export function updateFloor(root, model) {
  const layout = buildLayout(model);
  if (root.dataset.mounted !== 'floor' || root.dataset.layout !== layout.signature) {
    root.innerHTML = skeleton(model, layout);
    root.dataset.mounted = 'floor';
    root.dataset.layout = layout.signature;
    roamers.clear();
    wireFloor(root.querySelector('.floor'));
  }
  const tokens = root.querySelector('.floor-tokens');
  for (const placement of placeEveryone(model, layout)) {
    let token = tokens.querySelector(`[data-agent="${CSS.escape(placement.member.name)}"]`);
    if (!token) {
      token = createToken(placement.member);
      tokens.append(token);
    }
    applyPlacement(token, placement);
  }
  updateRoomState(root, model, layout);
}

// ---------------------------------------------------------------- Layout

function buildLayout(model) {
  const visible = model.members.filter((m) => !m.guest || model.agents[m.name]?.last);
  const seats = { ...(model.seats ?? {}) };
  if (!seats[model.mainAgent]) seats[model.mainAgent] = 'main';

  const taken = new Set(Object.values(seats));
  let next = 1;
  for (const member of visible.filter((m) => !seats[m.name])) {
    while (taken.has(`desk-${next}`)) next += 1;
    seats[member.name] = `desk-${next}`;
    taken.add(`desk-${next}`);
  }

  const deskNumbers = Object.values(seats).filter((s) => s.startsWith('desk-')).map((s) => Number(s.slice(5)));
  const deskCount = Math.max(MinimumDesks, ...deskNumbers);
  const deskSpots = openOfficeDeskSpots(deskCount);
  const spotOf = (seat) => fixedSpots[seat] ?? deskSpots[Number(seat.slice(5)) - 1] ?? fixedSpots.main;
  const reviewer = visible.find((m) => seats[m.name] === 'review') ?? null;
  const owners = Object.fromEntries(Object.entries(seats).map(([name, seat]) => [seat, name]));

  return {
    visible,
    spotFor: (name) => spotOf(seats[name] ?? 'main'),
    deskSpots,
    reviewer,
    owners,
    signature: `${deskCount}|${reviewer?.name ?? ''}|${visible.map((m) => `${m.name}=${seats[m.name]}`).join(',')}`,
  };
}

/** Up to six desks in a 3×2 grid; more desks switch to four columns and add rows. */
function openOfficeDeskSpots(count) {
  if (count <= MinimumDesks) {
    return [[12, 66], [31, 66], [50, 66], [12, 89], [31, 89], [50, 89]];
  }
  const columns = 4;
  const rows = Math.ceil(count / columns);
  const xs = [10, 26, 42, 58];
  return Array.from({ length: count }, (_, i) => {
    const row = Math.floor(i / columns);
    const y = rows === 1 ? 70 : 60 + (row * 32) / (rows - 1);
    return [xs[i % columns], Math.round(y)];
  });
}

// ---------------------------------------------------------------- Who goes where

function placeEveryone(model, layout) {
  const visitors = [...officeVisitorSpots];
  return layout.visible.map((member) => ({ member, ...placeFor(member, model, layout, visitors) }));
}

function placeFor(member, model, layout, visitors) {
  const name = member.name;
  const state = model.agents[name];
  const own = layout.spotFor(name);

  if (name === model.mainAgent) {
    if (state.status === 'waiting') return { spot: leadDoorSpot, mood: 'waiting', icon: '🙋', text: 'Boss, I need you!' };
    if (state.status === 'idle') return { roam: true, mood: 'idle', icon: '💤', text: member.persona.idleLine };
    return deskPlace(own, state);
  }

  const justBriefed = model.tickets.find((t) => t.assignee === name && model.now - t.createdAt < BriefingWindowMs && (!t.startedAt || model.now - t.startedAt < 6000));
  if (justBriefed && visitors.length) {
    return { spot: visitors.shift(), mood: 'briefing', icon: '📨', text: `Got it: ${justBriefed.title}` };
  }
  const justReported = model.tickets.find((t) => t.assignee === name && t.report && model.now - (t.endedAt ?? 0) < ReportingWindowMs);
  if (justReported && visitors.length) {
    return { spot: visitors.shift(), mood: 'reporting', icon: '📬', text: `Done: ${justReported.title}` };
  }
  if (state.status === 'working' || state.status === 'thinking') {
    return deskPlace(own, state);
  }
  return { roam: true, mood: 'idle', icon: '💤', text: member.persona.idleLine };
}

function deskPlace(spot, state) {
  const bubble = state.bubble;
  const icon = bubble.icon ?? toolIcon(bubble.tool);
  return { spot, mood: state.status === 'idle' ? 'at-desk' : state.status, icon, text: bubble.text, seated: true };
}

// ---------------------------------------------------------------- Tokens

function createToken(member) {
  const token = document.createElement('button');
  token.className = 'token';
  token.dataset.agent = member.name;
  token.style.setProperty('--c', member.persona.color);
  token.style.setProperty('--face', '1');
  token.title = `${member.persona.nickname} (${member.name}). Click to say hi, double-click for their terminal.`;
  token.innerHTML = `
    <span class="token-bubble"><span class="token-icon"></span> <span class="token-text"></span></span>
    <span class="token-emote" aria-hidden="true"></span>
    <span class="token-body">${characterSvg(member.persona)}</span>
    <span class="token-shadow"></span>
    <span class="token-name">${escapeHtml(member.persona.nickname)}</span>`;
  token.addEventListener('click', (event) => {
    event.stopPropagation();
    greet(token);
  });
  token.addEventListener('dblclick', (event) => {
    event.stopPropagation();
    window.dispatchEvent(new CustomEvent('board:open-terminal', { detail: member.name }));
  });
  token.addEventListener('pointerenter', () => token.classList.add('happy'));
  token.addEventListener('pointerleave', () => {
    if (!token.dataset.greeting) token.classList.remove('happy');
  });
  return token;
}

function applyPlacement(token, placement) {
  const name = token.dataset.agent;
  token.classList.toggle('seated', Boolean(placement.seated));
  setMood(token, placement.mood);
  if (!token.dataset.greeting) {
    token.querySelector('.token-icon').textContent = placement.icon ?? '';
    token.querySelector('.token-text').textContent = shorten(placement.text, 70);
  }

  if (placement.roam) {
    if (!roamers.has(name)) {
      const start = currentSpot(token) ?? randomRoamPoint();
      roamers.set(name, { x: start[0], y: start[1], nextMoveAt: Date.now() + 300 + Math.random() * 1500, curious: hashOf(name) % 3 !== 0 });
      if (!currentSpot(token)) moveTo(token, start, { instant: true });
    }
    return;
  }
  roamers.delete(name);
  moveTo(token, placement.spot);
}

function setMood(token, mood) {
  for (const cls of [...token.classList]) {
    if (cls.startsWith('mood-')) token.classList.remove(cls);
  }
  token.classList.add(`mood-${mood}`);
}

function currentSpot(token) {
  if (!token.dataset.spot) return null;
  return token.dataset.spot.split(',').map(Number);
}

/** Walks the token to a spot at a steady speed, facing the direction of travel. */
function moveTo(token, spot, { instant = false } = {}) {
  const [x, y] = spot;
  const from = currentSpot(token);
  const key = `${x},${y}`;
  if (token.dataset.spot === key) return 0;
  const distance = from ? Math.hypot(x - from[0], y - from[1]) : 0;
  const seconds = instant || !from ? 0 : Math.min(7, Math.max(0.8, distance / WalkSpeedPercentPerSecond));
  token.style.transitionDuration = `${seconds}s`;
  if (from && Math.abs(x - from[0]) > 0.5) token.style.setProperty('--face', x < from[0] ? '-1' : '1');
  if (seconds > 0) {
    token.classList.add('walking');
    clearTimeout(Number(token.dataset.walkTimer));
    token.dataset.walkTimer = String(setTimeout(() => token.classList.remove('walking'), seconds * 1000));
  }
  token.dataset.spot = key;
  token.style.left = `${x}%`;
  token.style.top = `${y}%`;
  return seconds * 1000;
}

// ---------------------------------------------------------------- Roaming

function roamTick() {
  if (!floorEl?.isConnected) return;
  const now = Date.now();
  for (const [name, roamer] of roamers) {
    const token = floorEl.querySelector(`.token[data-agent="${CSS.escape(name)}"]`);
    if (!token || now < roamer.nextMoveAt || token.dataset.greeting) continue;

    const cursorActive = cursor.inside && now - cursor.at < CursorAttentionMs;
    let target;
    let poi = null;
    if (cursorActive && roamer.curious && Math.random() < 0.55) {
      const angle = Math.random() * Math.PI * 2;
      target = clampToFloor([cursor.x + Math.cos(angle) * 5, cursor.y + Math.sin(angle) * 4 + 3]);
    } else if (Math.random() < 0.35) {
      poi = pointsOfInterest[Math.floor(Math.random() * pointsOfInterest.length)];
      target = [poi.at[0] + (Math.random() * 4 - 2), poi.at[1] + (Math.random() * 3 - 1.5)];
    } else {
      target = randomRoamPoint();
    }

    const walkMs = moveTo(token, target.map((v) => Math.round(v * 10) / 10));
    roamer.x = target[0];
    roamer.y = target[1];
    roamer.nextMoveAt = now + walkMs + 2500 + Math.random() * 6000;
    if (poi) setTimeout(() => emote(token, poi.emote, poi.text), walkMs);
    else if (Math.random() < 0.3) setTimeout(() => emote(token, ambientEmotes[Math.floor(Math.random() * ambientEmotes.length)]), walkMs);
  }
}

function randomRoamPoint() {
  const total = roamZones.reduce((sum, z) => sum + z.weight, 0);
  let pick = Math.random() * total;
  const zone = roamZones.find((z) => (pick -= z.weight) < 0) ?? roamZones[0];
  return [zone.x[0] + Math.random() * (zone.x[1] - zone.x[0]), zone.y[0] + Math.random() * (zone.y[1] - zone.y[0])];
}

function clampToFloor([x, y]) {
  return [Math.min(95, Math.max(5, x)), Math.min(95, Math.max(12, y))];
}

// ---------------------------------------------------------------- Cursor play

function wireFloor(floor) {
  floorEl = floor;
  if (!roamTimer) roamTimer = setInterval(roamTick, RoamTickMs);

  floor.addEventListener('pointermove', (event) => {
    const rect = floor.getBoundingClientRect();
    cursor.x = ((event.clientX - rect.left) / rect.width) * 100;
    cursor.y = ((event.clientY - rect.top) / rect.height) * 100;
    cursor.at = Date.now();
    cursor.inside = true;
    lookAtCursor(floor, event.clientX, event.clientY);
  });
  floor.addEventListener('pointerleave', () => {
    cursor.inside = false;
    for (const token of floor.querySelectorAll('.token')) {
      token.style.setProperty('--look-x', '0px');
      token.style.setProperty('--look-y', '0px');
    }
  });
}

/** Everyone's eyes follow the cursor; idle agents also turn to face it. */
function lookAtCursor(floor, clientX, clientY) {
  for (const token of floor.querySelectorAll('.token')) {
    const body = token.querySelector('.token-body').getBoundingClientRect();
    const dx = clientX - (body.left + body.width / 2);
    const dy = clientY - (body.top + body.height * 0.3);
    const length = Math.max(1, Math.hypot(dx, dy));
    const reach = Math.min(1, length / 60);
    token.style.setProperty('--look-x', `${((dx / length) * 1.3 * reach).toFixed(2)}px`);
    token.style.setProperty('--look-y', `${((dy / length) * 1.1 * reach).toFixed(2)}px`);
    if (roamers.has(token.dataset.agent) && !token.classList.contains('walking') && Math.abs(dx) > 8) {
      token.style.setProperty('--face', dx < 0 ? '-1' : '1');
    }
  }
}

function greet(token) {
  token.dataset.greeting = '1';
  token.classList.add('happy', 'hop');
  const text = greetings[Math.floor(Math.random() * greetings.length)];
  token.querySelector('.token-icon').textContent = '';
  token.querySelector('.token-text').textContent = text;
  token.classList.add('greeting');
  spawnHearts(token);
  clearTimeout(Number(token.dataset.greetTimer));
  token.dataset.greetTimer = String(setTimeout(() => {
    delete token.dataset.greeting;
    token.classList.remove('happy', 'hop', 'greeting');
  }, 2200));
}

function spawnHearts(token) {
  for (let i = 0; i < 4; i += 1) {
    const heart = document.createElement('span');
    heart.className = 'heart';
    heart.textContent = ['💖', '💕', '✨', '💗'][i];
    heart.style.setProperty('--dx', `${(Math.random() * 40 - 20).toFixed(0)}px`);
    heart.style.animationDelay = `${i * 90}ms`;
    token.append(heart);
    setTimeout(() => heart.remove(), 1500 + i * 90);
  }
}

function emote(token, symbol, text) {
  if (!token.isConnected || token.dataset.greeting) return;
  const el = token.querySelector('.token-emote');
  el.textContent = symbol;
  el.classList.remove('pop');
  void el.offsetWidth; // restart the animation
  el.classList.add('pop');
  if (text && token.classList.contains('mood-idle')) token.querySelector('.token-text').textContent = text;
}

// ---------------------------------------------------------------- Rooms

function updateRoomState(root, model, layout) {
  const lastFailure = model.checks.failures.at(-1);
  const alarm = lastFailure && model.now - lastFailure.ts < AlarmWindowMs;
  root.querySelector('.ci-rack').classList.toggle('alarm', Boolean(alarm));
  root.querySelector('.ci-label').textContent = alarm ? '🚨 build broke!' : `✅ ${model.checks.turnsChecked} checks`;

  const active = model.tickets.filter((t) => t.status === 'progress' || t.status === 'review' || t.status === 'todo');
  root.querySelector('.whiteboard').innerHTML = active.length
    ? active.slice(0, 6).map((t) => `<span class="postit" data-action="open-ticket" data-ticket="${t.key}" title="${escapeHtml(t.title)}">${t.key}</span>`).join('')
    : '<span class="whiteboard-empty">sprint goal: 🚀</span>';

  // Monitors glow while their owner is working at the desk.
  for (const deskEl of root.querySelectorAll('.desk-set')) {
    const owner = layout.owners[deskEl.dataset.seat];
    const status = owner ? model.agents[owner]?.status : null;
    deskEl.classList.toggle('on', status === 'working' || status === 'thinking');
  }

  const hour = new Date(model.now).getHours();
  root.querySelector('.floor').classList.toggle('night', hour >= 19 || hour < 7);
  root.querySelector('.floor-clock').textContent = `🕒 ${timeOfDay(model.now)}`;
}

function skeleton(model, layout) {
  const lead = model.memberByName[model.mainAgent];
  const leadName = lead?.persona.nickname ?? 'the lead';
  const leadRoom = lead ? `${lead.persona.avatar} ${escapeHtml(leadName)}'s office` : '🚪 Lead office';
  const reviewRoom = layout.reviewer ? `${layout.reviewer.persona.avatar} Review & CI corner` : '🚦 CI corner';
  const openDesks = layout.deskSpots.map(([x, y], i) => deskSet(x, y, `desk-${i + 1}`)).join('');
  return `
    <section class="view floor-view">
      <header class="view-head">
        <div>
          <h2>🗺️ Office Floor</h2>
          <p>Busy agents sit at their desks; idle ones wander about. Move your mouse around: they notice. Click someone to say hi, double-click for their terminal.</p>
        </div>
      </header>
      <p class="floor-hint">← Swipe to look around the office →</p>
      <div class="floor-scroll">
      <div class="floor">
        <div class="window-strip" style="left:4%;width:20%"></div>
        <div class="window-strip" style="left:30%;width:19%"></div>
        <div class="window-strip" style="left:57%;width:38%"></div>
        <div class="room room-lead" style="left:1%;top:2%;width:25%;height:41%"><span class="room-label">${leadRoom}</span>
          <span class="furniture" style="left:84%;top:22%">🗄️</span><span class="furniture" style="left:10%;top:84%">🪴</span>
          <span class="rug rug-lead"></span>
          <span class="door" style="left:88%;top:97%"></span></div>
        <div class="room room-meeting" style="left:27%;top:2%;width:25%;height:41%"><span class="room-label">📐 Whiteboard room</span>
          <div class="whiteboard"></div>
          <span class="furniture" style="left:24%;top:80%">🪑</span><span class="furniture" style="left:76%;top:80%">🪑</span>
          <span class="door" style="left:50%;top:97%"></span></div>
        <div class="room room-lounge" style="left:53%;top:2%;width:46%;height:41%"><span class="room-label">☕ Lounge</span>
          <span class="rug rug-lounge"></span>
          <span class="furniture big" style="left:9%;top:76%">☕</span><span class="furniture big" style="left:35%;top:84%">🛋️</span>
          <span class="furniture" style="left:94%;top:84%">🪴</span><span class="furniture" style="left:59%;top:86%">🎮</span>
          <span class="furniture" style="left:76%;top:86%">🍩</span><span class="furniture" style="left:92%;top:30%">🖼️</span>
          <span class="door" style="left:20%;top:97%"></span></div>
        <div class="room room-open" style="left:${openOffice.left}%;top:${openOffice.top}%;width:${openOffice.width}%;height:${openOffice.height}%"><span class="room-label">💻 Open office</span>
          <span class="furniture" style="left:93%;top:14%">📚</span><span class="furniture" style="left:93%;top:78%">🚰</span>
          <span class="furniture" style="left:4%;top:44%">🪴</span><span class="furniture" style="left:93%;top:46%">🪴</span></div>
        <div class="room room-review" style="left:73%;top:45%;width:26%;height:53%"><span class="room-label">${reviewRoom}</span>
          <div class="ci-rack"><span class="ci-light"></span><span class="ci-light"></span><span class="ci-light"></span></div>
          <span class="ci-label"></span><span class="furniture" style="left:14%;top:88%">🌵</span></div>
        <div class="desks-layer">
          ${deskSet(...fixedSpots.main, 'main')}
          ${openDesks}
          ${layout.reviewer ? deskSet(...fixedSpots.review, 'review') : ''}
        </div>
        <span class="floor-clock"></span>
        <div class="floor-tokens"></div>
      </div>
      </div>
    </section>`;
}

/** A desk with a monitor in front and an office chair behind, centred on an agent's spot. */
function deskSet(x, y, seat) {
  const extras = ['☕', '🪴', '📎', '🧸', '🍪', '📒'];
  const extra = extras[hashOf(seat) % extras.length];
  return `
    <div class="desk-set" data-seat="${seat}" style="left:${x}%;top:${y}%">
      <span class="chair" aria-hidden="true"></span>
      <span class="desk-top"><span class="monitor"></span><span class="desk-extra">${extra}</span></span>
    </div>`;
}
