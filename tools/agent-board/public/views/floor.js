// Office floor: a little top-down office where agents walk between rooms based on what they do.
// Unlike the other views it keeps its DOM between updates, so agents can visibly walk (CSS transitions).
// The layout is generic: the main agent gets the office, seats come from the roster
// ('main' | 'whiteboard' | 'review' | 'desk-N'), and helpers without a seat take the next free desk.
import { characterSvg } from '../character.js';
import { hashOf } from '../persona-generator.js';
import { escapeHtml, shorten, timeOfDay, toolIcon } from '../util.js';

const BriefingWindowMs = 20_000;
const ReportingWindowMs = 15_000;
const AlarmWindowMs = 90_000;
const MinimumDesks = 6;

// Positions are percentages of the floor (x, y). Tokens stand on these spots.
const fixedSpots = { main: [13, 24], whiteboard: [38, 26], review: [86, 66] };
const officeVisitorSpots = [[21, 15], [21, 31], [6, 33]];
const leadDoorSpot = [24, 40];
const loungeSeats = [[61, 22], [69, 30], [77, 22], [85, 30], [61, 34], [93, 22], [77, 34], [69, 16]];
const idleActivities = ['☕', '🎮', '📖', '🧘', '🍩', '🎧', '🧩', '🪴'];
const openOffice = { left: 1, top: 45, width: 71, height: 53 };

export function updateFloor(root, model) {
  const layout = buildLayout(model);
  if (root.dataset.mounted !== 'floor' || root.dataset.layout !== layout.signature) {
    root.innerHTML = skeleton(model, layout);
    root.dataset.mounted = 'floor';
    root.dataset.layout = layout.signature;
  }
  const tokens = root.querySelector('.floor-tokens');
  for (const placement of placeEveryone(model, layout)) {
    let token = tokens.querySelector(`[data-agent="${CSS.escape(placement.member.name)}"]`);
    if (!token) {
      token = createToken(placement.member);
      tokens.append(token);
    }
    moveToken(token, placement);
  }
  updateRoomState(root, model);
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

  return {
    visible,
    spotFor: (name) => spotOf(seats[name] ?? 'main'),
    deskSpots,
    reviewer,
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

// ---------------------------------------------------------------- Who stands where

function placeEveryone(model, layout) {
  const visitors = [...officeVisitorSpots];
  const seats = [...loungeSeats];
  return layout.visible.map((member) => ({ member, ...placeFor(member, model, layout, visitors, seats) }));
}

function placeFor(member, model, layout, visitors, seats) {
  const name = member.name;
  const state = model.agents[name];
  const own = layout.spotFor(name);

  if (name === model.mainAgent) {
    if (state.status === 'waiting') return { spot: leadDoorSpot, mood: 'waiting', icon: '🙋', text: 'Boss, I need you!' };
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
  const activity = idleActivities[hashOf(name) % idleActivities.length];
  return { spot: seats.shift() ?? own, mood: 'idle', icon: activity, text: member.persona.idleLine };
}

function deskPlace(spot, state) {
  const bubble = state.bubble;
  const icon = bubble.icon ?? toolIcon(bubble.tool);
  return { spot, mood: state.status === 'idle' ? 'at-desk' : state.status, icon, text: bubble.text };
}

// ---------------------------------------------------------------- DOM

function createToken(member) {
  const token = document.createElement('button');
  token.className = 'token';
  token.dataset.agent = member.name;
  token.dataset.action = 'open-terminal';
  token.style.setProperty('--c', member.persona.color);
  token.title = `${member.persona.nickname} (${member.name}): click for their terminal`;
  token.innerHTML = `
    <span class="token-bubble"><span class="token-icon"></span> <span class="token-text"></span></span>
    <span class="token-body">${characterSvg(member.persona)}</span>
    <span class="token-shadow"></span>
    <span class="token-name">${escapeHtml(member.persona.nickname)}</span>`;
  return token;
}

function moveToken(token, placement) {
  const [x, y] = placement.spot;
  const key = `${x},${y}`;
  if (token.dataset.spot && token.dataset.spot !== key) {
    token.classList.add('walking');
    clearTimeout(Number(token.dataset.walkTimer));
    token.dataset.walkTimer = String(setTimeout(() => token.classList.remove('walking'), 1700));
  }
  token.dataset.spot = key;
  token.style.left = `${x}%`;
  token.style.top = `${y}%`;
  token.className = `token mood-${placement.mood}${token.classList.contains('walking') ? ' walking' : ''}`;
  token.querySelector('.token-icon').textContent = placement.icon ?? '';
  token.querySelector('.token-text').textContent = shorten(placement.text, 70);
}

function updateRoomState(root, model) {
  const lastFailure = model.checks.failures.at(-1);
  const alarm = lastFailure && model.now - lastFailure.ts < AlarmWindowMs;
  root.querySelector('.ci-rack').classList.toggle('alarm', Boolean(alarm));
  root.querySelector('.ci-label').textContent = alarm ? '🚨 build broke!' : `✅ ${model.checks.turnsChecked} checks`;

  const active = model.tickets.filter((t) => t.status === 'progress' || t.status === 'review' || t.status === 'todo');
  root.querySelector('.whiteboard').innerHTML = active.length
    ? active.slice(0, 6).map((t) => `<span class="postit" data-action="open-ticket" data-ticket="${t.key}" title="${escapeHtml(t.title)}">${t.key}</span>`).join('')
    : '<span class="whiteboard-empty">sprint goal: 🚀</span>';

  const hour = new Date(model.now).getHours();
  root.querySelector('.floor').classList.toggle('night', hour >= 19 || hour < 7);
  root.querySelector('.floor-clock').textContent = `🕒 ${timeOfDay(model.now)}`;
}

function skeleton(model, layout) {
  const lead = model.memberByName[model.mainAgent];
  const leadName = lead?.persona.nickname ?? 'the lead';
  const leadRoom = lead ? `${lead.persona.avatar} ${escapeHtml(leadName)}'s office` : '🚪 Lead office';
  const reviewRoom = layout.reviewer ? `${layout.reviewer.persona.avatar} Review & CI corner` : '🚦 CI corner';
  return `
    <section class="view floor-view">
      <header class="view-head">
        <h2>🗺️ Office Floor</h2>
        <p class="muted">Agents walk to ${escapeHtml(leadName)}'s office for briefs and reports, work at their desks, and chill in the lounge when idle. Click anyone to see their terminal.</p>
      </header>
      <div class="floor">
        <div class="room room-lead" style="left:1%;top:2%;width:25%;height:41%"><span class="room-label">${leadRoom}</span>
          <span class="furniture" style="left:40%;top:42%">🗄️</span><span class="furniture" style="left:8%;top:12%">🪴</span>
          <span class="door" style="left:88%;top:96%"></span></div>
        <div class="room room-meeting" style="left:27%;top:2%;width:25%;height:41%"><span class="room-label">📐 Whiteboard room</span>
          <div class="whiteboard"></div><span class="furniture" style="left:80%;top:72%">🪑</span></div>
        <div class="room room-lounge" style="left:53%;top:2%;width:46%;height:41%"><span class="room-label">☕ Lounge</span>
          <span class="furniture big" style="left:5%;top:86%">☕</span><span class="furniture big" style="left:30%;top:88%">🛋️</span>
          <span class="furniture" style="left:95%;top:86%">🪴</span><span class="furniture" style="left:55%;top:88%">🎮</span>
          <span class="furniture" style="left:75%;top:88%">🍩</span></div>
        <div class="room room-open" style="left:${openOffice.left}%;top:${openOffice.top}%;width:${openOffice.width}%;height:${openOffice.height}%"><span class="room-label">💻 Open office</span>
          ${layout.deskSpots.map(([x, y]) => openOfficeDesk(x, y)).join('')}
          <span class="furniture" style="left:94%;top:10%">📚</span><span class="furniture" style="left:94%;top:80%">🚰</span></div>
        <div class="room room-review" style="left:73%;top:45%;width:26%;height:53%"><span class="room-label">${reviewRoom}</span>
          <div class="ci-rack"><span class="ci-light"></span><span class="ci-light"></span><span class="ci-light"></span></div>
          <span class="ci-label"></span></div>
        ${layout.reviewer ? floorDesk(...fixedSpots.review) : ''}
        <span class="floor-clock"></span>
        <div class="floor-tokens"></div>
      </div>
    </section>`;
}

/** Desks inside the open office use floor coordinates converted to the room's own coordinates. */
function openOfficeDesk(x, y) {
  const left = ((x - openOffice.left) / openOffice.width) * 100;
  const top = ((y - openOffice.top) / openOffice.height) * 100;
  return `<span class="desk-furniture" style="left:${left}%;top:${top}%">💻</span>`;
}

function floorDesk(x, y) {
  return `<span class="desk-furniture floor-level" style="left:${x}%;top:${y}%">💻</span>`;
}
