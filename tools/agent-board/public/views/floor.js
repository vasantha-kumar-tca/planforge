// Office floor: a little top-down office where agents walk between rooms based on what they do.
// Unlike the other views it keeps its DOM between updates, so agents can visibly walk (CSS transitions).
import { characterSvg } from '../character.js';
import { escapeHtml, shorten, timeOfDay, toolIcon } from '../util.js';

const BriefingWindowMs = 20_000;
const ReportingWindowMs = 15_000;
const AlarmWindowMs = 90_000;

// Positions are percentages of the floor (x, y). Tokens stand on these spots.
const deskSpots = {
  'scrum-master': [13, 24],
  'solution-architect': [38, 26],
  'backend-dev': [12, 66],
  'ai-agent-engineer': [31, 66],
  'frontend-dev': [50, 66],
  'test-engineer': [12, 89],
  'docs-sync': [31, 89],
  'code-reviewer': [86, 66],
};
const guestDesk = [50, 89];
const officeVisitorSpots = [[21, 15], [21, 31], [6, 33]];
const samDoorSpot = [24, 40];
const loungeSeats = [[61, 22], [69, 30], [77, 22], [85, 30], [61, 34], [93, 22], [77, 34], [69, 16]];
const idleActivities = ['☕', '🎮', '📖', '🧘', '🍩', '🎧', '🧩', '🪴'];

export function updateFloor(root, model) {
  if (root.dataset.mounted !== 'floor') {
    root.innerHTML = skeleton();
    root.dataset.mounted = 'floor';
  }
  const placements = placeEveryone(model);
  const tokens = root.querySelector('.floor-tokens');

  for (const placement of placements) {
    let token = tokens.querySelector(`[data-agent="${CSS.escape(placement.member.name)}"]`);
    if (!token) {
      token = createToken(placement.member);
      tokens.append(token);
    }
    moveToken(token, placement);
  }
  updateRoomState(root, model);
}

// ---------------------------------------------------------------- Who stands where

function placeEveryone(model) {
  const visible = model.members.filter((m) => !m.guest || model.agents[m.name]?.last);
  const visitors = [...officeVisitorSpots];
  const seats = [...loungeSeats];
  return visible.map((member) => {
    const place = placeFor(member, model, visitors, seats);
    return { member, ...place };
  });
}

function placeFor(member, model, visitors, seats) {
  const name = member.name;
  const state = model.agents[name];
  const own = deskSpots[name] ?? guestDesk;

  if (name === model.mainAgent) {
    if (state.status === 'waiting') return { spot: samDoorSpot, mood: 'waiting', icon: '🙋', text: 'Boss, I need you!' };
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
  const activity = idleActivities[hash(name) % idleActivities.length];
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

function skeleton() {
  return `
    <section class="view floor-view">
      <header class="view-head">
        <h2>🗺️ Office Floor</h2>
        <p class="muted">Agents walk to Sam's office for briefs and reports, work at their desks, and chill in the lounge when idle. Click anyone to see their terminal.</p>
      </header>
      <div class="floor">
        <div class="room room-sam" style="left:1%;top:2%;width:25%;height:41%"><span class="room-label">📋 Sam's office</span>
          <span class="furniture" style="left:40%;top:42%">🗄️</span><span class="furniture" style="left:8%;top:12%">🪴</span>
          <span class="door" style="left:88%;top:96%"></span></div>
        <div class="room room-meeting" style="left:27%;top:2%;width:25%;height:41%"><span class="room-label">📐 Whiteboard room</span>
          <div class="whiteboard"></div><span class="furniture" style="left:80%;top:72%">🪑</span></div>
        <div class="room room-lounge" style="left:53%;top:2%;width:46%;height:41%"><span class="room-label">☕ Lounge</span>
          <span class="furniture big" style="left:5%;top:86%">☕</span><span class="furniture big" style="left:30%;top:88%">🛋️</span>
          <span class="furniture" style="left:95%;top:86%">🪴</span><span class="furniture" style="left:55%;top:88%">🎮</span>
          <span class="furniture" style="left:75%;top:88%">🍩</span></div>
        <div class="room room-open" style="left:1%;top:45%;width:71%;height:53%"><span class="room-label">💻 Open office</span>
          ${desk(12, 66)}${desk(31, 66)}${desk(50, 66)}${desk(12, 89)}${desk(31, 89)}${desk(50, 89)}
          <span class="furniture" style="left:94%;top:10%">📚</span><span class="furniture" style="left:94%;top:80%">🚰</span></div>
        <div class="room room-review" style="left:73%;top:45%;width:26%;height:53%"><span class="room-label">🧐 Review & CI corner</span>
          <div class="ci-rack"><span class="ci-light"></span><span class="ci-light"></span><span class="ci-light"></span></div>
          <span class="ci-label"></span></div>
        ${floorDesk(86, 66)}
        <span class="floor-clock"></span>
        <div class="floor-tokens"></div>
      </div>
    </section>`;
}

/** A desk drawn relative to the whole floor (positions match the tokens' coordinate space). */
function desk(x, y) {
  return floorDesk(x, y, true);
}

function floorDesk(x, y, insideOpenOffice = false) {
  // Desks inside the open-office room are positioned in floor coordinates converted to room coordinates.
  if (insideOpenOffice) {
    const left = ((x - 1) / 71) * 100;
    const top = ((y - 45) / 53) * 100;
    return `<span class="desk-furniture" style="left:${left}%;top:${top}%">💻</span>`;
  }
  return `<span class="desk-furniture floor-level" style="left:${x}%;top:${y}%">💻</span>`;
}

function hash(text) {
  let h = 0;
  for (const ch of text) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  return h;
}
