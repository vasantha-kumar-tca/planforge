// Office floor: a cosy, illustrated office where the agent team lives.
//
// Behaviour
// - Busy agents walk to their desk and sit; briefs and reports happen in the lead's office; the
//   lead waits at their door when they need you.
// - Idle agents live calmly: they pick an activity (sofa, beanbag, coffee, window, whiteboard,
//   bookshelf, water cooler, a chat with a colleague, a sit at their own desk), walk there slowly
//   along the hallway and through doorways, and stay a while before choosing again.
// - Cursor: eyes follow it; if it rests, one curious agent strolls over; hover = happy face,
//   click = greeting with hearts, double-click = their terminal.
//
// - Biscuit the office cat naps in sunny spots, eats, grooms, rubs against people, and is
//   curious about the cursor. She also hops onto a desk nobody is using, and hops off when its
//   agent comes back. Click her for a purr.
// - Names are hidden until you hover or focus a character (tokens are buttons).
// - Dance party: when a ticket is delivered or the build turns green again after failing,
//   everyone dances under falling confetti. The 🎉 button throws one any time.
//
// Movement follows a small walking map (rooms, doorways, hallway) instead of straight lines, so
// nobody walks through walls. The DOM is kept between updates so walking animates.
import { CatName, catPersona, catSvg } from '../cat.js';
import { characterSvg, skinToneOf, sleeveOf } from '../character.js';
import { dragLines } from '../drag-lines.js';
import { furniture } from '../furniture.js';
import { hashOf } from '../persona-generator.js';
import { escapeHtml, shorten, timeOfDay, toolIcon } from '../util.js';

const BriefingWindowMs = 20_000;
const ReportingWindowMs = 15_000;
const AlarmWindowMs = 90_000;
const MinimumDesks = 6;
const WalkSpeed = 3.4; // floor-percent per second: slow and steady
const TickMs = 1000;
const CursorRestMs = 1400;
const CuriosityCooldownMs = 18_000;
const CatSpeed = 5; // cats trot a little faster than people stroll
const PartyMs = 9000;
const ConfettiPieces = 70;
const confettiColors = ['#ff6f91', '#ffc75f', '#845ec2', '#00c9a7', '#4d8bf5', '#f9f871', '#ff9671'];

// Weighted so the empty-desk spot (a free desk is picked when she chooses it) comes up now and then.
const catDeskSpot = { onDesk: true, weight: 3, doing: 'loaf', emote: '😸', text: 'Claimed an empty desk.', stay: [30, 80] };

// Biscuit's favourite places: sunny window spots, rugs, the beanbag, under desks, her bowl.
const catSpots = [
  { at: [64, 12], doing: 'nap', emote: '💤', text: 'Sunbathing by the window.', stay: [45, 120] },
  { at: [36, 12], doing: 'nap', emote: '💤', text: 'Napping in the sun.', stay: [45, 120] },
  { at: [70, 28], doing: 'groom', emote: '✨', text: 'Grooming on the rug.', stay: [20, 40] },
  { at: [87, 26], doing: 'nap', emote: '💤', text: 'Stole the beanbag.', stay: [60, 140] },
  { at: [86, 85], doing: 'nap', emote: '💤', text: 'Curled up on the rug.', stay: [50, 120] },
  { at: [31, 72], doing: 'sit', emote: '👀', text: 'Hiding under a desk.', stay: [20, 45] },
  { at: [50, 94], doing: 'sit', emote: '🐾', text: 'Watching the office.', stay: [20, 40] },
  { at: [8, 45.5], doing: 'eat', emote: '🐟', text: 'Snack time!', stay: [12, 20] },
  { at: [45, 44.5], doing: 'groom', emote: '✨', text: 'Stretching in the hallway.', stay: [12, 25] },
  catDeskSpot,
];
const CatHopMs = 420; // hopping up onto, or down from, a desk (also the CSS hop animation: --cat-hop-ms)
const CatRetryDeskMs = 4000; // how long she sulks before choosing again after losing a desk race
const CatAfterEvictionMs = 1500; // how long she waits on the floor after being shooed off a desk
// Her token is anchored below her feet (her body, shadow and name label hang above the anchor), so these
// offsets from a desk's seat put her paws on the isometric desk top or on the floor in front of it.
const CatDeskTopPct = 3.2;
const CatDeskFrontPct = 8.5;
const CatDeskLayerBoost = 18; // draws her above the desk (+5) and its typing arms (+7) while she is on it
const CatRoomEdgeMarginPct = 1; // she never stands closer than this to a room's bottom wall
const CatDeskTaken = 2; // an agent whose desk or destination is this close to a desk is using it
const catGreetings = ['Mrrp! 💕', 'Purrrr…', '*slow blink*', 'Meow?', '*headbutt*', 'Prrrt!'];

// ---------------------------------------------------------------- Isometric 2:1 projection
// All simulation coordinates (rooms, nodes, hangouts, desks, actors) stay in logical floor-space
// (u: 0..100 west->east, v: 0..100 north->south). Rendering and pointer hit-testing project to/from
// a 2:1 isometric diamond inside the 1600×1060 stage.
const ISO = {
  vw: 1600,
  vh: 1060,
  ox: 730, // North (0, 0) X
  oy: 190, // North (0, 0) Y (headroom above for 115px extruded back walls)
  ux: 760, // +100u X delta (exact 2:1 slope: 380 / 760 = 0.5)
  uy: 380, // +100u Y delta
  vx: -620, // +100v X delta (exact 2:1 slope: 310 / 620 = 0.5)
  vy: 310, // +100v Y delta
};
const ISO_DET = ISO.ux * ISO.vy - ISO.vx * ISO.uy;

/** Logical floor (u, v) in 0..100 -> stage SVG pixel coordinates [x, y] in 1600×1060. */
function isoPx(u, v) {
  const nu = u / 100;
  const nv = v / 100;
  return [ISO.ox + nu * ISO.ux + nv * ISO.vx, ISO.oy + nu * ISO.uy + nv * ISO.vy];
}

/** Logical floor (u, v) in 0..100 -> CSS percentage [leftPct, topPct] inside .floor. */
function isoProject(u, v) {
  const [px, py] = isoPx(u, v);
  return [(px / ISO.vw) * 100, (py / ISO.vh) * 100];
}

/** CSS percentage [sxPct, syPct] inside .floor -> logical floor [u, v] in 0..100. */
function isoUnproject(sxPct, syPct) {
  const dx = (sxPct / 100) * ISO.vw - ISO.ox;
  const dy = (syPct / 100) * ISO.vh - ISO.oy;
  const u = ((dx * ISO.vy - dy * ISO.vx) / ISO_DET) * 100;
  const v = ((ISO.ux * dy - ISO.uy * dx) / ISO_DET) * 100;
  return [u, v];
}

/** Depth-sorted z-index for a logical floor point (monotonically increasing down the screen). */
function isoZ(u, v) {
  return Math.round(isoProject(u, v)[1] * 10);
}

// ---------------------------------------------------------------- Floor plan (percent of the floor)
const rooms = {
  lead: { x: [1, 26], y: [2, 40] },
  meeting: { x: [27, 52], y: [2, 40] },
  lounge: { x: [53, 99], y: [2, 40] },
  hall: { x: [1, 99], y: [40, 49] },
  open: { x: [1, 72], y: [49, 98] },
  review: { x: [73, 99], y: [49, 98] },
};
const fixedSpots = { main: [13, 28], whiteboard: [40, 27], review: [86, 70] };
const officeVisitorSpots = [[21, 19], [21, 33], [6, 33]];
const leadDoorSpot = [22, 44.5];

// Walking map: nodes and the corridors between them.
const nodes = {
  c1: [6, 44.5], c2: [20, 44.5], c3: [40, 44.5], c4: [55, 44.5], c5: [66, 44.5], c6: [86, 44.5], c7: [95, 44.5],
  dLead: [20, 40], dMeet: [40, 40], dLounge: [66, 40], dOpen1: [20, 49], dOpen2: [55, 49], dReview: [86, 49],
  l1: [20, 34], l2: [12, 33],
  m1: [40, 34], m2: [33, 31],
  g1: [66, 34], g2: [78, 31], g3: [90, 31], g4: [60, 21], g5: [80, 19],
  o1: [20, 56], o2: [55, 56], o7: [38, 56], o3: [6, 78], o4: [21, 78], o5: [40, 78], o6: [60, 78], o8: [66, 62], o9: [66, 90],
  r1: [86, 56], r2: [86, 82],
};
const edges = [
  ['c1', 'c2'], ['c2', 'c3'], ['c3', 'c4'], ['c4', 'c5'], ['c5', 'c6'], ['c6', 'c7'],
  ['c2', 'dLead'], ['dLead', 'l1'], ['l1', 'l2'],
  ['c3', 'dMeet'], ['dMeet', 'm1'], ['m1', 'm2'],
  ['c5', 'dLounge'], ['dLounge', 'g1'], ['g1', 'g2'], ['g2', 'g3'], ['g1', 'g4'], ['g2', 'g5'], ['g4', 'g5'],
  ['c2', 'dOpen1'], ['dOpen1', 'o1'], ['c4', 'dOpen2'], ['dOpen2', 'o2'], ['o1', 'o7'], ['o7', 'o2'],
  ['o1', 'o4'], ['o7', 'o5'], ['o2', 'o6'], ['o3', 'o4'], ['o4', 'o5'], ['o5', 'o6'], ['o6', 'o8'], ['o6', 'o9'], ['o2', 'o8'],
  ['c6', 'dReview'], ['dReview', 'r1'], ['r1', 'r2'],
];
const neighbours = buildNeighbours();

// Places idle agents like to be, spread evenly across every room so the team never clumps.
const hangouts = [
  // Lead office
  { id: 'lead-window', at: [10, 12], pose: 'stand', emote: '☁️', text: 'Cloud watching.', stay: [12, 25] },
  { id: 'lead-chair', at: [7, 31], pose: 'sit', emote: '📖', text: 'Reading the roadmap.', stay: [25, 55] },
  // Meeting / whiteboard room
  { id: 'whiteboard', at: [42, 16], pose: 'stand', emote: '✏️', text: 'Doodling on the whiteboard.', stay: [12, 25] },
  { id: 'meeting-chair-1', at: [33, 33], pose: 'sit', emote: '🤔', text: 'Thinking quietly.', stay: [20, 45] },
  { id: 'meeting-chair-2', at: [48, 33], pose: 'sit', emote: '📝', text: 'Taking notes.', stay: [20, 45] },
  // Lounge (well-spaced across the room)
  { id: 'coffee', at: [60, 17], pose: 'stand', emote: '☕', text: 'Coffee time!', stay: [10, 20] },
  { id: 'sofa-left', at: [68, 32], pose: 'sit', emote: '😌', text: 'Comfy sofa…', stay: [30, 65] },
  { id: 'window-lounge', at: [77, 11], pose: 'stand', emote: '✨', text: 'Nice view.', stay: [12, 25] },
  { id: 'beanbag-1', at: [90, 23], pose: 'sit', emote: '🎮', text: 'One more level.', stay: [30, 70] },
  { id: 'beanbag-2', at: [94, 35], pose: 'sit', emote: '📖', text: 'Good book.', stay: [30, 70] },
  // Hallway
  { id: 'hall-west', at: [15, 44.5], pose: 'stand', emote: '🙆', text: 'Stretch break!', stay: [8, 14] },
  { id: 'hall-east', at: [76, 44.5], pose: 'stand', emote: '🎵', text: 'Humming a tune.', stay: [8, 14] },
  // Open office
  { id: 'plant', at: [6, 58], pose: 'stand', emote: '🪴', text: 'Watering the plant.', stay: [10, 18] },
  { id: 'bookshelf', at: [65, 57], pose: 'stand', emote: '📚', text: 'Browsing books.', stay: [12, 22] },
  { id: 'open-center', at: [26, 76], pose: 'stand', emote: '💡', text: 'Pondering an idea.', stay: [10, 20] },
  { id: 'water', at: [65, 92], pose: 'stand', emote: '💧', text: 'Hydrating.', stay: [10, 16] },
  // Review & CI corner
  { id: 'review-ci', at: [84, 57], pose: 'stand', emote: '🔍', text: 'Checking the build lights.', stay: [12, 22] },
  { id: 'review-armchair', at: [92, 88], pose: 'sit', emote: '🍵', text: 'Tea in the quiet corner.', stay: [25, 50] },
];
const greetings = ['Hi boss! 👋', 'Need anything?', 'Hehe, hello!', "I'm on it! ✨", 'You found me!', 'Coffee? ☕', '*happy wiggle*', 'Ready for a ticket!'];
const chatLines = ['Did you see the build?', 'Lunch later?', 'Nice hoodie!', 'Tabs or spaces? 😏', 'Teach me that trick!'];
const DragThresholdPx = 6;
const DropSquashMs = 450; // how long the "just dropped" squash animation class stays (also the CSS animation: --drop-squash-ms)
const JustDraggedMs = 140; // swallow the click that follows a drag
const DragEmoteIntervalMs = 750;
const DragEscalateMs = 1800;
const PoutBeforeActingMs = 1500; // sulk this long, then walk back (or go quiet)
const PoutEndsMs = 3000;
const RepeatDragWindowMs = 20_000; // drags closer together than this count as harassment
const AtPostGraceMs = 30_000;
const GreetingMs = 2400;

const actors = new Map(); // name -> { pos, mode, walkId, hangout, nextDecisionAt, curiousAt }
const reserved = new Map(); // hangout id -> agent name
const cursor = { x: 0, y: 0, movedAt: 0, inside: false, visitedAt: 0 };
let activeDrag = null;
let floorEl = null;
let tickTimer = null;
let currentLayout = null;
let floorSize = null; // { width, height } of the floor in px, measured once per resize
let lookFrame = 0; // pending requestAnimationFrame for the eyes-follow-cursor update
let lookPoint = null;
const measurements = new WeakMap(); // token -> sizes measured once, so moving never forces layout
const floorResizeObserver = new ResizeObserver(onFloorResized);

export function updateFloor(root, model) {
  const layout = buildLayout(model);
  currentLayout = layout;
  if (root.dataset.mounted !== 'floor' || root.dataset.layout !== layout.signature) {
    cancelDrag();
    for (const token of root.querySelectorAll('.token')) clearDropAftermath(token);
    root.innerHTML = skeleton(model, layout);
    root.dataset.mounted = 'floor';
    root.dataset.layout = layout.signature;
    actors.clear();
    reserved.clear();
    resetCelebrations();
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
  ensureCat(tokens);
  celebrateNews(model);
  updateRoomState(root, model, layout);
}

// ---------------------------------------------------------------- Seats and desks

function buildLayout(model) {
  const visible = model.members.filter((m) => !m.guest || model.agents[m.name]?.last);
  const seats = { ...(model.seats ?? {}) };
  if (!seats[model.mainAgent]) seats[model.mainAgent] = 'main';
  // A 'whiteboard' seat can arrive from the model, but the whiteboard is furniture, not a desk:
  // nothing is drawn there for the agent to sit and type at. Drop the seat so the loop below
  // hands that agent a numbered desk in the open office instead.
  for (const [name, seat] of Object.entries(seats)) {
    if (seat === 'whiteboard') delete seats[name];
  }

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
  const deskSeats = [
    { seat: 'main', spot: fixedSpots.main },
    ...deskSpots.map((spot, i) => ({ seat: `desk-${i + 1}`, spot })),
    ...(reviewer ? [{ seat: 'review', spot: fixedSpots.review }] : []),
  ];
  const owners = Object.fromEntries(Object.entries(seats).map(([name, seat]) => [seat, name]));

  return {
    visible,
    seats,
    spotFor: (name) => spotOf(seats[name] ?? 'main'),
    deskSpots,
    deskSeats,
    reviewer,
    owners,
    signature: `${deskCount}|${reviewer?.name ?? ''}|${visible.map((m) => `${m.name}=${seats[m.name]}`).join(',')}`,
  };
}

/** Up to six desks in a well-spaced 3×2 isometric grid; more desks switch to four columns. */
function openOfficeDeskSpots(count) {
  if (count <= MinimumDesks) {
    return [[12, 63], [35, 63], [57, 63], [14, 88], [37, 88], [59, 88]];
  }
  const columns = 4;
  const rows = Math.ceil(count / columns);
  const xs = [10, 27, 44, 60];
  return Array.from({ length: count }, (_, i) => {
    const row = Math.floor(i / columns);
    const y = rows === 1 ? 70 : 61 + (row * 31) / (rows - 1);
    return [xs[i % columns], Math.round(y)];
  });
}

// ---------------------------------------------------------------- What each agent should be doing

function placeEveryone(model, layout) {
  const visitors = [...officeVisitorSpots];
  return layout.visible.map((member) => ({ member, ...placeFor(member, model, layout, visitors) }));
}

function placeFor(member, model, layout, visitors) {
  const name = member.name;
  const state = model.agents[name];
  const own = layout.spotFor(name);

  if (name === model.mainAgent) {
    if (state.status === 'waiting') return { spot: leadDoorSpot, pose: 'stand', mood: 'waiting', icon: '🙋', text: 'Boss, I need you!' };
    if (state.status === 'idle') return { roam: true, mood: 'idle', icon: '💤', text: member.persona.idleLine };
    return deskPlace(own, state);
  }
  if (state.status === 'working' || state.status === 'thinking') return deskPlace(own, state); // working means at your own desk
  const justBriefed = model.tickets.find((t) => t.assignee === name && model.now - t.createdAt < BriefingWindowMs && (!t.startedAt || model.now - t.startedAt < 6000));
  if (justBriefed && visitors.length) {
    return { spot: visitors.shift(), pose: 'stand', mood: 'briefing', icon: '📨', text: `Got it: ${justBriefed.title}` };
  }
  const justReported = model.tickets.find((t) => t.assignee === name && t.report && model.now - (t.endedAt ?? 0) < ReportingWindowMs);
  if (justReported && visitors.length) {
    return { spot: visitors.shift(), pose: 'stand', mood: 'reporting', icon: '📬', text: `Done: ${justReported.title}` };
  }
  return { roam: true, mood: 'idle', icon: '💤', text: member.persona.idleLine };
}

function deskPlace(spot, state) {
  const bubble = state.bubble;
  return { spot, pose: 'sit', mood: state.status === 'idle' ? 'at-desk' : state.status, icon: bubble.icon ?? toolIcon(bubble.tool), text: bubble.text };
}

function applyPlacement(token, placement) {
  const name = token.dataset.agent;
  setMood(token, placement.mood);
  const actor = actors.get(name) ?? createActor(token, placement);
  const modeKey = placement.roam ? 'roam' : `${placement.spot.join(',')}|${placement.pose}`;
  if (actor.mode !== modeKey) clearDropAftermath(token); // a new duty overrides any sulking left over from a drag
  if (!token.dataset.greeting && !token.classList.contains('dragging') && !token.classList.contains('pouting') && (placement.mood !== 'idle' || !token.dataset.activityText)) {
    setBubble(token, placement.icon, placement.text);
  }

  if (placement.roam) {
    if (actor.mode !== 'roam') {
      actor.mode = 'roam';
      actor.nextDecisionAt = Date.now() + 3000 + Math.random() * 6000; // finished work: stretch, then wander off
    }
    return;
  }
  actor.post = placement;
  if (actor.mode === modeKey) return;
  actor.mode = modeKey;
  release(name);
  if (actor.dragging) return; // dropped agents walk back to their post (see returnToPost)
  delete token.dataset.activityText;
  walkTo(token, placement.spot, placement.pose);
}

/** New tokens appear already settled (no long walk on page load). */
function createActor(token, placement) {
  const name = token.dataset.agent;
  let start = placement.spot;
  let pose = placement.pose ?? 'stand';
  if (placement.roam) {
    const hangout = pickHangout(name, true);
    start = hangout?.at ?? nodes.c3;
    pose = hangout?.pose ?? 'stand';
    if (hangout) {
      reserved.set(hangout.id, name);
      token.dataset.activityText = hangout.text;
      setBubble(token, hangout.emote, hangout.text);
    }
  }
  const actor = { pos: start, mode: placement.roam ? 'roam' : `${start.join(',')}|${pose}`, walkId: 0, nextDecisionAt: Date.now() + 15_000 + Math.random() * 45_000 };
  actors.set(name, actor);
  place(token, start, 0);
  setPose(token, pose);
  return actor;
}

// ---------------------------------------------------------------- Calm idle life

function tick() {
  if (!floorEl?.isConnected) return;
  const now = Date.now();
  maybeVisitCursor(now);
  evictCatFromClaimedDesk();
  for (const [name, actor] of actors) {
    if ((actor.mode !== 'roam' && actor.mode !== 'cat') || actor.walking || actor.dragging || now < actor.nextDecisionAt) continue;
    const token = tokenOf(name);
    if (!token || token.dataset.greeting || token.classList.contains('pouting')) continue;
    if (actor.mode === 'cat') chooseCatActivity(token, actor, now);
    else chooseActivity(token, actor, now);
  }
}

function chooseActivity(token, actor, now) {
  const name = token.dataset.agent;
  release(name);

  // Often just stay put a while longer: nobody moves all the time.
  if (Math.random() < 0.45) {
    actor.nextDecisionAt = now + 15_000 + Math.random() * 25_000;
    return;
  }
  // Sometimes visit a colleague who is idling somewhere and have a chat.
  const friend = Math.random() < 0.2 ? idleFriendOf(name) : null;
  if (friend) {
    const [fx, fy] = friend.actor.pos;
    const spot = clampToRoom([fx + (fx > 50 ? -5 : 5), fy + 1], fx, fy);
    walkTo(token, spot, 'stand', () => {
      faceTowards(token, [fx, fy], spot);
      faceTowards(friend.token, spot, [fx, fy]);
      const line = chatLines[Math.floor(Math.random() * chatLines.length)];
      setActivity(token, '💬', line);
      emote(token, '💬');
      setTimeout(() => emote(friend.token, '😄'), 900);
    });
    actor.nextDecisionAt = now + 15_000 + Math.random() * 10_000;
    return;
  }
  // Their own desk is a nice place to idle too.
  if (Math.random() < 0.15 && currentLayout) {
    walkTo(token, currentLayout.spotFor(name), 'sit', () => setActivity(token, '☕', 'Sipping coffee at my desk.'));
    actor.nextDecisionAt = now + 40_000 + Math.random() * 40_000;
    return;
  }
  const hangout = pickHangout(name, false);
  if (!hangout) {
    actor.nextDecisionAt = now + 8000;
    return;
  }
  reserved.set(hangout.id, name);
  const travelMs = walkTo(token, hangout.at, hangout.pose, () => {
    setActivity(token, hangout.emote, hangout.text);
    emote(token, hangout.emote);
  });
  const [minStay, maxStay] = hangout.stay;
  const StayStretch = 1.5; // linger longer than the listed minimum: calm, not busy
  actor.nextDecisionAt = now + travelMs + (minStay + Math.random() * (maxStay - minStay)) * StayStretch * 1000;
}

/** Picks a free hangout that keeps the team evenly spread across rooms and away from crowds. */
function pickHangout(name, initial) {
  const current = [...reserved.entries()].find(([, who]) => who === name)?.[0];
  const free = hangouts.filter((h) => !reserved.has(h.id) && h.id !== current);
  if (!free.length) return null;

  // Count how many people are already in each room so under-populated rooms are chosen first.
  const roomCounts = {};
  const occupied = [];
  for (const [id] of reserved) {
    const h = hangouts.find((item) => item.id === id);
    if (!h) continue;
    const r = roomOf(h.at) ?? 'hall';
    roomCounts[r] = (roomCounts[r] ?? 0) + 1;
    occupied.push(h.at);
  }
  for (const [other, actor] of actors) {
    if (other === name || other === CatName || !actor.pos) continue;
    occupied.push(actor.pos);
  }

  const minRoomCount = Math.min(...free.map((h) => roomCounts[roomOf(h.at) ?? 'hall'] ?? 0));
  const leastCrowded = free.filter((h) => (roomCounts[roomOf(h.at) ?? 'hall'] ?? 0) <= minRoomCount);

  // Score each candidate by its distance to the nearest person, keeping everyone well spaced.
  const scored = leastCrowded.map((h) => {
    const nearest = occupied.length
      ? Math.min(...occupied.map(([ox, oy]) => Math.hypot(h.at[0] - ox, h.at[1] - oy)))
      : 100;
    const jitter = initial ? (hashOf(`${name}:${h.id}`) % 9) : Math.random() * 14;
    return { h, score: nearest + jitter };
  });
  scored.sort((a, b) => b.score - a.score);
  return scored[0].h;
}

function idleFriendOf(name) {
  const candidates = [...actors.entries()].filter(([other, a]) => other !== name && a.mode === 'roam' && !a.walking && !a.dragging);
  if (!candidates.length) return null;
  const [friendName, friendActor] = candidates[Math.floor(Math.random() * candidates.length)];
  const token = tokenOf(friendName);
  return token ? { actor: friendActor, token } : null;
}

function release(name) {
  for (const [id, who] of reserved) {
    if (who === name) reserved.delete(id);
  }
}

function setActivity(token, icon, text) {
  token.dataset.activityText = text;
  if (!token.dataset.greeting && token.classList.contains('mood-idle')) setBubble(token, icon, text);
}

// ---------------------------------------------------------------- Walking along paths

/** Walks the token along the walking map to a spot, then takes a pose. Returns the travel time. */
function walkTo(token, target, pose = 'stand', onArrive = null) {
  const actor = actors.get(token.dataset.agent);
  if (!actor) return 0;
  const walkId = ++actor.walkId;
  const speed = actor.speed ?? WalkSpeed;
  const route = [...findPath(actor.pos, target), target];
  const totalMs = route.reduce((sum, point, i) => sum + segmentMs(i === 0 ? actor.pos : route[i - 1], point, speed), 0);

  actor.walking = true;
  actor.target = target;
  setPose(token, 'stand');
  token.classList.add('walking');
  let from = actor.pos;
  const step = (index) => {
    if (actor.walkId !== walkId) return;
    if (index >= route.length) {
      actor.walking = false;
      token.classList.remove('walking');
      setPose(token, pose);
      onArrive?.();
      return;
    }
    const point = route[index];
    const ms = segmentMs(from, point, speed);
    faceTowards(token, point, from);
    place(token, point, ms);
    actor.pos = point;
    from = point;
    setTimeout(() => step(index + 1), ms);
  };
  step(0);
  return totalMs;
}

function segmentMs(a, b, speed = WalkSpeed) {
  return Math.round((Math.hypot(b[0] - a[0], b[1] - a[1]) / speed) * 1000);
}

/** Shortest route through the walking map between the nodes nearest to start and end. */
function findPath(start, end) {
  const from = nearestNode(start);
  const to = nearestNode(end);
  if (!from || !to || from === to) return from && Math.hypot(start[0] - nodes[from][0], start[1] - nodes[from][1]) > 4 ? [nodes[from]] : [];
  const distance = { [from]: 0 };
  const previous = {};
  const queue = new Set(Object.keys(nodes));
  while (queue.size) {
    let current = null;
    for (const n of queue) if (distance[n] !== undefined && (current === null || distance[n] < distance[current])) current = n;
    if (current === null || current === to) break;
    queue.delete(current);
    for (const next of neighbours[current]) {
      const d = distance[current] + Math.hypot(nodes[next][0] - nodes[current][0], nodes[next][1] - nodes[current][1]);
      if (distance[next] === undefined || d < distance[next]) {
        distance[next] = d;
        previous[next] = current;
      }
    }
  }
  const path = [];
  for (let n = to; n; n = previous[n]) path.unshift(nodes[n]);
  return path;
}

/** Nearest walking-map node in the same room, so routes never start through a wall. */
function nearestNode(point) {
  const room = roomOf(point);
  let best = null;
  let bestDistance = Infinity;
  for (const [id, at] of Object.entries(nodes)) {
    if (room && roomOf(at) !== room && !id.startsWith('d')) continue;
    const d = Math.hypot(at[0] - point[0], at[1] - point[1]);
    if (d < bestDistance) {
      best = id;
      bestDistance = d;
    }
  }
  return best;
}

function roomOf([x, y]) {
  return Object.entries(rooms).find(([, r]) => x >= r.x[0] && x <= r.x[1] && y >= r.y[0] && y < r.y[1])?.[0] ?? null;
}

function clampToRoom([x, y], refX, refY) {
  const room = rooms[roomOf([refX, refY])] ?? rooms.hall;
  return [Math.min(room.x[1] - 3, Math.max(room.x[0] + 3, x)), Math.min(room.y[1] - 2, Math.max(room.y[0] + 6, y))];
}

function buildNeighbours() {
  const map = Object.fromEntries(Object.keys(nodes).map((n) => [n, []]));
  for (const [a, b] of edges) {
    map[a].push(b);
    map[b].push(a);
  }
  return map;
}

// ---------------------------------------------------------------- Token DOM

function createToken(member) {
  const token = document.createElement('button');
  token.className = 'token pose-stand';
  token.dataset.agent = member.name;
  token.style.setProperty('--c', member.persona.color);
  token.style.setProperty('--face', '1');
  token.style.setProperty('--sway-delay', `${(hashOf(member.name) % 1000) / -500}s`);
  token.title = `${member.persona.nickname} (${member.name}). Click to say hi, drag to move, double-click for their terminal.`;
  token.innerHTML = `
    <span class="token-bubble"><span class="token-icon"></span> <span class="token-text"></span></span>
    <span class="token-emote" aria-hidden="true"></span>
    <span class="token-body">${characterSvg(member.persona)}</span>
    <span class="token-shadow"></span>
    <span class="token-name">${escapeHtml(member.persona.nickname)}</span>`;
  token.addEventListener('click', (event) => {
    event.stopPropagation();
    if (token.dataset.justDragged) return;
    greet(token);
  });
  token.addEventListener('dblclick', (event) => {
    event.stopPropagation();
    window.dispatchEvent(new CustomEvent('board:open-terminal', { detail: member.name }));
  });
  token.addEventListener('pointerenter', () => {
    if (!token.classList.contains('dragging') && !token.classList.contains('pouting')) token.classList.add('happy');
    setPeek(token, true);
  });
  token.addEventListener('pointerleave', () => {
    if (!token.dataset.greeting) token.classList.remove('happy');
    setPeek(token, token.matches(':focus-visible')); // keyboard focus keeps the full bubble open
  });
  token.addEventListener('focus', () => setPeek(token, true));
  token.addEventListener('blur', () => setPeek(token, token.matches(':hover')));
  enableDrag(token);
  return token;
}

/**
 * Moves a token to logical floor position (u, v), projected into isometric screen coordinates,
 * kept inside the floor, and returns the logical position actually used.
 * Measurements are cached (see `measure`), and all reads happen before the style writes, so
 * moving a token never forces a layout.
 */
function place(token, [u, v], ms) {
  const sizes = measure(token);
  const clampedU = Math.min(98.5, Math.max(1.5, u));
  const clampedV = Math.min(98.5, Math.max(2.5, v));
  const [rawSx, rawSy] = isoProject(clampedU, clampedV);
  const [keptSx, keptSy] = sizes ? keepInsideFloor(sizes, rawSx, rawSy) : [rawSx, rawSy];
  const fit = sizes ? overlayFit(sizes, keptSx, keptSy) : null;
  token.style.transitionDuration = `${ms}ms`;
  token.style.left = `${keptSx}%`;
  token.style.top = `${keptSy}%`;
  token.style.zIndex = String(Math.round(keptSy * 10) + (token.dataset.onDesk ? CatDeskLayerBoost : 0));
  if (fit) applyOverlayFit(token, fit);
  return [clampedU, clampedV];
}

/**
 * The sizes needed to keep a token and its overlays inside the floor. Reading them forces layout,
 * so they are measured once per token and floor size; `forgetMeasurements` / `onFloorResized`
 * invalidate them. Returns null while the floor is not laid out (for example when hidden).
 */
function measure(token) {
  floorSize ??= floorEl ? { width: floorEl.clientWidth, height: floorEl.clientHeight } : null;
  if (!floorSize?.width || !floorSize.height) return null;
  const cached = measurements.get(token);
  if (cached) return cached;
  const bubble = token.querySelector('.token-bubble');
  const emoteEl = token.querySelector('.token-emote');
  if (!token.offsetHeight || !bubble || !emoteEl) return null;
  const sizes = {
    floorWidth: floorSize.width,
    floorHeight: floorSize.height,
    tokenWidth: token.offsetWidth,
    tokenHeight: token.offsetHeight,
    bubbleWidth: bubble.offsetWidth,
    bubbleHeight: bubble.offsetHeight,
    emoteFontPx: parseFloat(getComputedStyle(emoteEl).fontSize),
  };
  measurements.set(token, sizes);
  return sizes;
}

function forgetMeasurements(token) {
  measurements.delete(token);
}

/**
 * Where the speech bubble and emote must go so they stay fully inside the floor: below the
 * character when the top wall is too close, and nudged sideways (`bubbleShift`) at the left and
 * right walls. Pure arithmetic on cached sizes.
 */
function overlayFit(sizes, x, y) {
  const margin = 4;
  const centerPx = (x / 100) * sizes.floorWidth;
  const topPx = (y / 100) * sizes.floorHeight - sizes.tokenHeight * 0.92;
  const roomAbove = topPx;
  const roomBelow = sizes.floorHeight - (topPx + sizes.tokenHeight);

  const bubbleNeed = sizes.bubbleHeight + 10 + margin; // bubble, its arrow and gap
  const halfBubble = sizes.bubbleWidth / 2;
  const overLeft = margin - (centerPx - halfBubble);
  const overRight = centerPx + halfBubble - (sizes.floorWidth - margin);
  const emoteNeed = sizes.emoteFontPx * 1.5 + 10 + margin; // glyph plus its rise animation
  const emoteTop = topPx + sizes.tokenHeight * 0.12;
  return {
    bubbleBelow: roomAbove < bubbleNeed && roomBelow > roomAbove,
    bubbleShift: Math.round(overLeft > 0 ? overLeft : overRight > 0 ? -overRight : 0),
    emoteBelow: emoteTop < emoteNeed && roomBelow > roomAbove,
  };
}

function applyOverlayFit(token, fit) {
  token.classList.toggle('bubble-below', fit.bubbleBelow);
  token.classList.toggle('emote-below', fit.emoteBelow);
  token.querySelector('.token-bubble').style.setProperty('--bubble-shift', `${fit.bubbleShift}px`);
}

/** Re-fits the overlays at the token's current position, e.g. after its bubble text changed. */
function fitOverlays(token) {
  const sizes = measure(token);
  const x = parseFloat(token.style.left);
  const y = parseFloat(token.style.top);
  if (!sizes || Number.isNaN(x) || Number.isNaN(y)) return;
  applyOverlayFit(token, overlayFit(sizes, x, y));
}

/**
 * Keeps the whole character (head to name label) inside the floor. The token is anchored at its
 * feet (translate -50% / -92%), so its height in pixels decides how close to the top wall it may
 * stand; this depends on the floor size, which is why percentages alone clip heads on small boards.
 */
function keepInsideFloor(sizes, x, y) {
  const edgePx = 14; // wall inset plus room for hop, drag-lift and sitting offsets
  const halfWidthPct = ((sizes.tokenWidth / 2 + edgePx) / sizes.floorWidth) * 100;
  const topPct = ((sizes.tokenHeight * 0.92 + edgePx) / sizes.floorHeight) * 100;
  const bottomPct = 100 - ((sizes.tokenHeight * 0.08 + edgePx) / sizes.floorHeight) * 100;
  return [
    Math.min(100 - halfWidthPct, Math.max(halfWidthPct, x)),
    Math.min(bottomPct, Math.max(topPct, y)),
  ];
}

/** After the floor changes size, put everyone who is standing still back inside it. */
function onFloorResized() {
  floorSize = null;
  const standing = [];
  for (const [name, actor] of actors) {
    const token = tokenOf(name);
    if (!token) continue;
    forgetMeasurements(token);
    if (!actor.walking && !actor.dragging) standing.push({ token, actor });
  }
  standing.forEach(({ token }) => measure(token)); // all reads first ...
  standing.forEach(({ token, actor }) => place(token, actor.pos, 0)); // ... then all writes
  alignDeskRigs(standing.map(({ token }) => token).filter((token) => token.classList.contains('typing')));
}

function setPose(token, pose) {
  token.classList.toggle('pose-sit', pose === 'sit');
  token.classList.toggle('pose-stand', pose !== 'sit');
  syncTyping(token);
}

/**
 * An agent types only while it is seated at its own desk and busy (working or thinking). Walking,
 * being dragged, or going idle changes the pose or mood, which calls this again and stops typing.
 * The `typing` class goes on the token (compact status pill, hidden SVG hands) and on its desk
 * (forearms, hands, lit keys) so both stay in step.
 */
function isTyping(token) {
  const busy = token.classList.contains('mood-working') || token.classList.contains('mood-thinking');
  return busy && token.classList.contains('pose-sit') && !token.classList.contains('walking') && !token.classList.contains('dragging');
}

function syncTyping(token) {
  const typing = isTyping(token);
  const changed = token.classList.contains('typing') !== typing;
  token.classList.toggle('typing', typing);
  deskOf(token)?.classList.toggle('typing', typing);
  if (!changed) return;
  if (typing) {
    alignDeskRigs([token]);
    token.classList.toggle('peek', token.matches(':hover, :focus-visible')); // already pointed at: keep the full bubble
  }
  forgetMeasurements(token); // the bubble switches between the status pill and the full bubble
  fitOverlays(token);
}

function deskOf(token) {
  const seat = currentLayout?.seats[token.dataset.agent];
  return seat ? floorEl?.querySelector(`.desk-set[data-seat="${seat}"]`) ?? null : null;
}

/**
 * Tells each desk where its seated agent really is (the one thing CSS cannot know, because the
 * character is kept inside the floor and sized in px), so the typing arms start at the sleeves.
 * All reads happen before the writes.
 */
function alignDeskRigs(tokens) {
  const seats = tokens.flatMap((token) => {
    const desk = deskOf(token);
    const box = token.getBoundingClientRect();
    if (!desk || !box.width) return [];
    const origin = desk.getBoundingClientRect();
    return [{ desk, x: box.left + box.width / 2 - origin.left, top: box.top - origin.top }];
  });
  for (const { desk, x, top } of seats) {
    desk.style.setProperty('--seat-x', `${x}px`);
    desk.style.setProperty('--seat-top', `${top}px`);
  }
}

/** Opens the full speech bubble in place of the status pill while the pointer or keyboard focus is on a typing agent. */
function setPeek(token, peeking) {
  if (token.classList.contains('peek') === peeking || (peeking && !token.classList.contains('typing'))) return;
  token.classList.toggle('peek', peeking);
  forgetMeasurements(token);
  fitOverlays(token);
}

function setMood(token, mood) {
  for (const cls of [...token.classList]) if (cls.startsWith('mood-')) token.classList.remove(cls);
  token.classList.add(`mood-${mood}`);
  syncTyping(token);
}

function setBubble(token, icon, text) {
  const iconEl = token.querySelector('.token-icon');
  const textEl = token.querySelector('.token-text');
  const shown = shorten(text ?? '', 70);
  if (iconEl.textContent === (icon ?? '') && textEl.textContent === shown) return; // unchanged: no re-measure
  iconEl.textContent = icon ?? '';
  textEl.textContent = shown;
  forgetMeasurements(token); // the bubble's size depends on its text
  fitOverlays(token);
}

function faceTowards(token, target, from) {
  const targetSx = Array.isArray(target) ? isoProject(target[0], target[1])[0] : target;
  const originSx = Array.isArray(from) ? isoProject(from[0], from[1])[0] : (from ?? Number(token.style.left.replace('%', '')));
  if (Math.abs(targetSx - originSx) > 0.35) token.style.setProperty('--face', targetSx < originSx ? '-1' : '1');
}

function tokenOf(name) {
  return floorEl?.querySelector(`.token[data-agent="${CSS.escape(name)}"]`) ?? null;
}

// ---------------------------------------------------------------- Cursor play

function wireFloor(floor) {
  floorEl = floor;
  if (!tickTimer) tickTimer = setInterval(tick, TickMs);
  floorResizeObserver.disconnect(); // one observer for the lifetime of the page, re-pointed at each new floor
  floorResizeObserver.observe(floor);
  cancelAnimationFrame(lookFrame);
  lookFrame = 0;
  floorSize = null;
  floor.style.setProperty('--cat-hop-ms', `${CatHopMs}ms`); // one source for these timings: the CSS animations read them
  floor.style.setProperty('--drop-squash-ms', `${DropSquashMs}ms`);
  floor.closest('.floor-view')?.querySelector('#party-button')?.addEventListener('click', () => throwParty('🎉 Party time! Great work, team!'));
  floor.addEventListener('pointermove', (event) => {
    const rect = floor.getBoundingClientRect();
    const sx = ((event.clientX - rect.left) / rect.width) * 100;
    const sy = ((event.clientY - rect.top) / rect.height) * 100;
    const [u, v] = isoUnproject(sx, sy);
    cursor.x = u;
    cursor.y = v;
    cursor.movedAt = Date.now();
    cursor.inside = true;
    scheduleLook(floor, event.clientX, event.clientY);
  });
  floor.addEventListener('pointerleave', () => {
    cursor.inside = false;
    cancelAnimationFrame(lookFrame);
    lookFrame = 0;
    for (const token of floor.querySelectorAll('.token')) {
      token.style.setProperty('--look-x', '0px');
      token.style.setProperty('--look-y', '0px');
    }
  });
}

/** Eyes follow the cursor at most once per frame, however many pointer events arrive. */
function scheduleLook(floor, clientX, clientY) {
  lookPoint = { clientX, clientY };
  if (lookFrame) return;
  lookFrame = requestAnimationFrame(() => {
    lookFrame = 0;
    if (floor.isConnected && lookPoint && !activeDrag) lookAtCursor(floor, lookPoint.clientX, lookPoint.clientY);
  });
}

function lookAtCursor(floor, clientX, clientY) {
  const tokens = [...floor.querySelectorAll('.token')];
  const bodies = tokens.map((token) => token.querySelector('.token-body').getBoundingClientRect()); // reads first
  tokens.forEach((token, i) => {
    const body = bodies[i];
    const dx = clientX - (body.left + body.width / 2);
    const dy = clientY - (body.top + body.height * 0.4);
    const length = Math.max(1, Math.hypot(dx, dy));
    const reach = Math.min(1, length / 60);
    token.style.setProperty('--look-x', `${((dx / length) * 1.2 * reach).toFixed(2)}px`);
    token.style.setProperty('--look-y', `${((dy / length) * 0.9 * reach).toFixed(2)}px`);
  });
}

/** When the cursor rests on the floor, the nearest idle agent strolls over to say hi. */
function maybeVisitCursor(now) {
  if (activeDrag || !cursor.inside || now - cursor.movedAt < CursorRestMs || now - cursor.visitedAt < CuriosityCooldownMs) return;
  const point = [cursor.x, cursor.y];
  if (!roomOf(point)) return;
  let nearest = null;
  for (const [name, actor] of actors) {
    if (actor.mode !== 'roam' || actor.walking || actor.dragging) continue;
    const d = Math.hypot(actor.pos[0] - point[0], actor.pos[1] - point[1]);
    if (!nearest || d < nearest.d) nearest = { name, actor, d };
  }
  if (!nearest) return;
  cursor.visitedAt = now;
  const token = tokenOf(nearest.name);
  release(nearest.name);
  const spot = clampToRoom([point[0], point[1] + 4], point[0], point[1]);
  walkTo(token, spot, 'stand', () => {
    setActivity(token, '👀', 'Ooh, what is that?');
    emote(token, '❓');
    token.classList.add('happy');
    setTimeout(() => token.classList.remove('happy'), 2500);
  });
  nearest.actor.nextDecisionAt = now + 25_000;
}

function greet(token) {
  token.dataset.greeting = '1';
  token.classList.add('happy', 'hop', 'greeting');
  const isCat = token.dataset.agent === CatName;
  if (isCat) token.classList.remove('napping');
  const lines = isCat ? catGreetings : greetings;
  setBubble(token, '', lines[Math.floor(Math.random() * lines.length)]);
  spawnHearts(token);
  clearTimeout(Number(token.dataset.greetTimer));
  token.dataset.greetTimer = String(setTimeout(() => {
    delete token.dataset.greeting;
    token.classList.remove('happy', 'hop', 'greeting');
    if (token.dataset.activityText && token.classList.contains('mood-idle')) setBubble(token, '', token.dataset.activityText);
  }, GreetingMs));
}

function spawnHearts(token) {
  for (let i = 0; i < 4; i += 1) {
    const heart = document.createElement('span');
    heart.className = 'heart';
    heart.textContent = ['💖', '💕', '✨', '💗'][i];
    heart.style.setProperty('--dx', `${(Math.random() * 40 - 20).toFixed(0)}px`);
    heart.style.animationDelay = `${i * 90}ms`;
    token.append(heart);
    setTimeout(() => heart.remove(), 1600 + i * 90);
  }
}

function emote(token, symbol) {
  if (!token?.isConnected || token.dataset.greeting) return;
  const el = token.querySelector('.token-emote');
  el.textContent = symbol;
  el.classList.remove('pop');
  void el.offsetWidth; // restart the animation
  el.classList.add('pop');
}

// ---------------------------------------------------------------- Drag idle characters (with cute fight-back)

function pick(list) {
  return list[Math.floor(Math.random() * list.length)];
}

function pointerToFloor(event) {
  const rect = floorEl.getBoundingClientRect();
  const sx = ((event.clientX - rect.left) / rect.width) * 100;
  const sy = ((event.clientY - rect.top) / rect.height) * 100;
  return isoUnproject(sx, sy);
}

/** Stops the timers a drop starts and clears the sulking look. Safe to call at any time. */
function clearDropAftermath(token) {
  clearTimeout(Number(token.dataset.poutTimer));
  clearTimeout(Number(token.dataset.fightTimer));
  clearTimeout(Number(token.dataset.dropTimer));
  token.classList.remove('pouting', 'dropped');
}

function cancelDrag() {
  if (!activeDrag) return;
  const { token, actor, pointerId, emoteTimer, escalateTimer, frame } = activeDrag;
  clearInterval(emoteTimer);
  clearTimeout(escalateTimer);
  cancelAnimationFrame(frame);
  actor.dragging = false;
  token.classList.remove('dragging', 'pouting');
  syncTyping(token);
  if (token.hasPointerCapture(pointerId)) token.releasePointerCapture(pointerId);
  activeDrag = null;
}

/** Agents with a duty (working, briefing, waiting) are not roaming: they belong at their post. */
function isAtPost(actor) {
  return actor.mode !== 'roam' && actor.mode !== 'cat';
}

/** After being dragged away, a working agent walks straight back to their own desk and sits down. */
function returnToPost(token, actor) {
  if (!token.isConnected || actor.dragging || !isAtPost(actor) || !actor.post) {
    token.classList.remove('pouting'); // nothing to walk back to: never leave the token sulking
    return;
  }
  const { spot, pose, icon, text } = actor.post;
  setBubble(token, '', pick(dragLines.person.fightBack));
  emote(token, '😤');
  walkTo(token, spot, pose, () => {
    token.classList.remove('pouting');
    setBubble(token, icon, text);
  });
}

/** Where the dragged token is drawn: the pointer, pulled back a little and squirming. */
function draggedPosition(drag) {
  const [targetX, targetY] = drag.lastTarget;
  const dx = targetX - drag.startPos[0];
  const dy = targetY - drag.startPos[1];
  const dist = Math.hypot(dx, dy);
  const pull = dist > 0.5 ? Math.min(1.8, dist * 0.14) : 0; // cute elastic resistance
  const squirmX = Math.sin(Date.now() / 65) * 0.55;
  const squirmY = Math.cos(Date.now() / 80) * 0.35;
  return [
    targetX - (dist > 0.5 ? (dx / dist) * pull : 0) + squirmX,
    targetY - (dist > 0.5 ? (dy / dist) * pull : 0) + squirmY,
  ];
}

/** Draws the dragged token at most once per frame, however many pointer events arrive. */
function scheduleDragFrame(drag) {
  if (drag.frame) return;
  drag.frame = requestAnimationFrame(() => {
    drag.frame = 0;
    if (activeDrag !== drag) return;
    faceTowards(drag.token, drag.lastTarget, drag.facingFrom);
    drag.facingFrom = drag.lastTarget;
    place(drag.token, draggedPosition(drag), 0);
  });
}

function startDrag(token, pending, event) {
  const { name, actor } = pending;
  const lines = name === CatName ? dragLines.cat : dragLines.person;
  clearDropAftermath(token);
  ++actor.walkId;
  actor.walking = false;
  actor.dragging = true;
  release(name);
  token.classList.remove('walking', 'happy', 'hop', 'greeting', 'napping', 'loafing', 'grooming', 'hopping');
  delete token.dataset.greeting;
  delete token.dataset.onDesk; // picked up: no longer on the desk
  actor.deskSeat = null;
  setPose(token, 'stand');
  token.classList.add('dragging');
  token.setPointerCapture(event.pointerId);

  const startPos = [...actor.pos];
  setBubble(token, '', pick(lines.protests));
  emote(token, name === CatName ? '😾' : '💢');

  const emoteTimer = setInterval(() => {
    if (activeDrag?.token === token) emote(token, pick(lines.dragEmotes));
  }, DragEmoteIntervalMs);
  const escalateTimer = setTimeout(() => {
    if (activeDrag?.token === token) setBubble(token, '', pick(lines.escalations));
  }, DragEscalateMs);

  activeDrag = { name, actor, token, pointerId: event.pointerId, startPos, lastTarget: startPos, facingFrom: startPos, frame: 0, emoteTimer, escalateTimer };
}

/** After the drop: at-post agents sulk and walk back; idle ones may fight back, or give up. */
function reactToDrop(token, drag, dropPos) {
  const { name, actor, startPos } = drag;
  const isCat = name === CatName;
  const lines = isCat ? dragLines.cat : dragLines.person;
  const now = Date.now();
  actor.dragCount = now - (actor.lastDragAt ?? 0) < RepeatDragWindowMs ? (actor.dragCount ?? 0) + 1 : 1;
  actor.lastDragAt = now;

  if (isAtPost(actor)) {
    actor.nextDecisionAt = now + AtPostGraceMs;
    setBubble(token, '', pick(lines.dropPouts));
    emote(token, '😤');
    token.dataset.fightTimer = String(setTimeout(() => returnToPost(token, actor), PoutBeforeActingMs));
    return;
  }

  const moved = Math.hypot(dropPos[0] - startPos[0], dropPos[1] - startPos[1]);
  const fightChance = actor.dragCount === 1 ? 0.65 : actor.dragCount === 2 ? 0.35 : 0;
  const surrendered = actor.dragCount >= 3;

  if (moved > 5 && Math.random() < fightChance) {
    fightBack(token, actor, startPos, isCat, lines, now);
    return;
  }
  const line = surrendered ? pick(lines.surrender) : pick(lines.dropPouts);
  setBubble(token, '', line);
  emote(token, surrendered ? '🏳️' : (isCat ? '😾' : '😤'));
  actor.nextDecisionAt = now + 30_000 + Math.random() * 25_000;
  token.dataset.poutTimer = String(setTimeout(() => {
    token.classList.remove('pouting'); // always, even if the token has gone or is being dragged again
    if (!token.isConnected || actor.dragging) return;
    if (isCat) {
      token.classList.toggle('loafing', surrendered || Math.random() < 0.5);
      token.dataset.activityText = surrendered ? 'Grumpily staying put.' : 'Fine, this spot is okay.';
      setBubble(token, '🐾', token.dataset.activityText);
    } else {
      setActivity(token, '😒', surrendered ? 'Staying right here… for now.' : 'Hmph. Fine.');
    }
  }, PoutEndsMs));
}

/** The dropped idle agent grumbles, then walks back to where they were picked up. */
function fightBack(token, actor, startPos, isCat, lines, now) {
  setBubble(token, '', pick(lines.dropPouts));
  emote(token, isCat ? '😾' : '💢');
  actor.nextDecisionAt = now + 20_000;
  token.dataset.fightTimer = String(setTimeout(() => {
    if (!token.isConnected || actor.dragging || isAtPost(actor)) {
      token.classList.remove('pouting'); // bailing out must not leave the token sulking forever
      return;
    }
    setBubble(token, '', pick(lines.fightBack));
    emote(token, isCat ? '😼' : '😤');
    const travelMs = walkTo(token, startPos, 'stand', () => {
      token.classList.remove('pouting');
      if (isCat) {
        settleCat(token, { doing: 'sit', emote: '😼', text: '*smug purr* Back in my spot.' });
      } else {
        setActivity(token, '😌', 'Back where I belong.');
        emote(token, '😌');
      }
    });
    actor.nextDecisionAt = Date.now() + travelMs + 20_000 + Math.random() * 20_000;
  }, PoutBeforeActingMs));
}

function enableDrag(token) {
  let pending = null;

  token.addEventListener('pointerdown', (event) => {
    if (event.button !== 0 || !floorEl) return;
    const name = token.dataset.agent;
    const actor = actors.get(name);
    if (!actor) return;
    pending = { pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, name, actor };
  });

  token.addEventListener('pointermove', (event) => {
    if (!pending || event.pointerId !== pending.pointerId) return;
    if (!activeDrag) {
      if (Math.hypot(event.clientX - pending.startX, event.clientY - pending.startY) < DragThresholdPx) return;
      startDrag(token, pending, event);
    }
    if (activeDrag.token !== token) return;
    event.preventDefault();
    activeDrag.lastTarget = pointerToFloor(event);
    scheduleDragFrame(activeDrag);
  });

  const finish = (event) => {
    if (!pending || event.pointerId !== pending.pointerId) return;
    const drag = activeDrag?.token === token ? activeDrag : null;
    pending = null;
    if (!drag) return;

    const pointerPos = pointerToFloor(event);
    cancelDrag();

    token.dataset.justDragged = '1';
    setTimeout(() => delete token.dataset.justDragged, JustDraggedMs);

    const dropPos = place(token, pointerPos, 0); // the position actually used, kept inside the floor
    drag.actor.pos = dropPos;
    drag.actor.target = dropPos;
    token.classList.add('dropped', 'pouting');
    token.dataset.dropTimer = String(setTimeout(() => token.classList.remove('dropped'), DropSquashMs));
    reactToDrop(token, drag, dropPos);
  };

  token.addEventListener('pointerup', finish);
  token.addEventListener('pointercancel', finish);
}

// ---------------------------------------------------------------- Biscuit the office cat

function ensureCat(tokens) {
  if (tokens.querySelector(`[data-agent="${CatName}"]`)) return;
  const token = document.createElement('button');
  token.className = 'token cat pose-stand mood-idle';
  token.dataset.agent = CatName;
  token.style.setProperty('--c', catPersona.color);
  token.style.setProperty('--face', '1');
  token.title = 'Biscuit, the office cat. Click to pet her, or drag to move her.';
  token.innerHTML = `
    <span class="token-bubble"><span class="token-icon"></span> <span class="token-text"></span></span>
    <span class="token-emote" aria-hidden="true"></span>
    <span class="token-body">${catSvg()}</span>
    <span class="token-shadow"></span>
    <span class="token-name">${catPersona.nickname} 🐾</span>`;
  token.addEventListener('click', (event) => {
    event.stopPropagation();
    if (token.dataset.justDragged) return;
    greet(token);
    spawnHearts(token);
  });
  token.addEventListener('pointerenter', () => {
    if (!token.classList.contains('dragging') && !token.classList.contains('pouting')) token.classList.add('happy');
  });
  token.addEventListener('pointerleave', () => {
    if (!token.dataset.greeting) token.classList.remove('happy');
  });
  enableDrag(token);
  tokens.append(token);

  const spot = pick(catSpots.filter((candidate) => !candidate.onDesk));
  actors.set(CatName, { pos: spot.at, mode: 'cat', walkId: 0, speed: CatSpeed, nextDecisionAt: Date.now() + 20_000 + Math.random() * 40_000 });
  place(token, spot.at, 0);
  settleCat(token, spot);
}

function chooseCatActivity(token, actor, now) {
  if (actor.deskSeat) {
    hopOffDesk(token, actor, () => chooseCatActivity(token, actor, Date.now()));
    return;
  }
  token.classList.remove('napping', 'loafing');
  const cursorResting = cursor.inside && now - cursor.movedAt > CursorRestMs && roomOf([cursor.x, cursor.y]);
  if (cursorResting && Math.random() < 0.4) {
    const spot = clampToRoom([cursor.x + 3, cursor.y + 3], cursor.x, cursor.y);
    walkTo(token, spot, 'stand', () => settleCat(token, { doing: 'sit', emote: '❓', text: 'What is that thing?' }));
    actor.nextDecisionAt = now + 25_000;
    return;
  }
  // Rub against whoever is sitting still nearby.
  const friend = Math.random() < 0.25 ? idleFriendOf(CatName) : null;
  if (friend) {
    const [fx, fy] = friend.actor.pos;
    const spot = clampToRoom([fx + (fx > 50 ? -3 : 3), fy + 1.5], fx, fy);
    walkTo(token, spot, 'stand', () => {
      settleCat(token, { doing: 'sit', emote: '💕', text: 'Rubbing against a friend.' });
      friend.token.classList.add('happy');
      setTimeout(() => friend.token.classList.remove('happy'), 3000);
      emote(friend.token, '😻');
    });
    actor.nextDecisionAt = now + 20_000 + Math.random() * 15_000;
    return;
  }
  const spot = pickCatSpot();
  const arrive = spot.desk ? () => hopOntoDesk(token, actor, spot) : () => settleCat(token, spot);
  const travelMs = walkTo(token, spot.desk ? deskFrontSpot(spot.desk.spot) : spot.at, 'stand', arrive);
  const [minStay, maxStay] = spot.stay;
  actor.nextDecisionAt = now + travelMs + (spot.desk ? CatHopMs : 0) + (minStay + Math.random() * (maxStay - minStay)) * 1000;
}

/** A random favourite spot; the empty-desk spot only counts while some desk is free, and names that desk. */
function pickCatSpot() {
  const freeDesks = currentLayout ? currentLayout.deskSeats.filter(({ seat }) => !isDeskInUse(seat)) : [];
  const candidates = catSpots.filter((spot) => !spot.onDesk || freeDesks.length);
  const total = candidates.reduce((sum, spot) => sum + (spot.weight ?? 1), 0);
  let roll = Math.random() * total;
  const chosen = candidates.find((spot) => (roll -= spot.weight ?? 1) < 0) ?? candidates[0];
  return chosen.onDesk ? { ...chosen, desk: pick(freeDesks), doing: Math.random() < 0.5 ? 'loaf' : 'sit' } : chosen;
}

/**
 * A desk is in use when its agent has a duty there (working agents hold their post even while they
 * are on their way or being dragged) or is, or is heading, right at it (idling at their own desk).
 * Desks with no agent, or whose agent is elsewhere, are free for Biscuit.
 */
function isDeskInUse(seat) {
  const desk = currentLayout?.deskSeats.find((candidate) => candidate.seat === seat);
  const actor = currentLayout?.owners[seat] ? actors.get(currentLayout.owners[seat]) : null;
  if (!desk || !actor) return false;
  const [x, y] = actor.mode === 'roam' ? actor.target ?? actor.pos : actor.post?.spot ?? actor.pos;
  return Math.hypot(x - desk.spot[0], y - desk.spot[1]) < CatDeskTaken;
}

/** The floor just in front of a desk, kept inside the desk's room (the bottom row of a four-column layout is close to the wall). */
function deskFrontSpot([x, y]) {
  const room = rooms[roomOf([x, y])] ?? rooms.open;
  return [x, Math.min(y + CatDeskFrontPct, room.y[1] - CatRoomEdgeMarginPct)];
}

/** Hops up onto the desk, unless its agent came back while she was walking over. */
function hopOntoDesk(token, actor, spot) {
  const { seat, spot: deskSpot } = spot.desk;
  if (isDeskInUse(seat)) {
    settleCat(token, { doing: 'sit', emote: '😼', text: 'Someone beat me to that desk.' });
    actor.nextDecisionAt = Date.now() + CatRetryDeskMs;
    return;
  }
  actor.deskSeat = seat;
  token.dataset.onDesk = seat;
  actor.pos = [deskSpot[0], deskSpot[1] + CatDeskTopPct];
  hopTo(token, actor, actor.pos, () => settleCat(token, spot));
}

/** Hops down to the floor in front of her desk, then carries on with `then`. */
function hopOffDesk(token, actor, then) {
  const desk = currentLayout?.deskSeats.find(({ seat }) => seat === actor.deskSeat);
  actor.deskSeat = null;
  token.classList.remove('napping', 'loafing', 'grooming');
  const ground = desk ? deskFrontSpot(desk.spot) : actor.pos;
  actor.pos = ground;
  hopTo(token, actor, ground, () => {
    delete token.dataset.onDesk;
    place(token, ground, 0); // back to the normal depth order
    then?.();
  });
}

/** A short arc to a spot, animated by the .hopping class; walkId guards against a drag in between. */
function hopTo(token, actor, spot, onLanded) {
  const walkId = ++actor.walkId;
  actor.walking = true;
  faceTowards(token, spot);
  token.classList.add('hopping');
  place(token, spot, CatHopMs);
  setTimeout(() => {
    if (actor.walkId !== walkId) return;
    actor.walking = false;
    token.classList.remove('hopping');
    onLanded();
  }, CatHopMs);
}

/** When the desk's agent heads back to it, Biscuit hops off and moves on soon after. */
function evictCatFromClaimedDesk() {
  const actor = actors.get(CatName);
  if (!actor?.deskSeat || actor.walking || actor.dragging || !isDeskInUse(actor.deskSeat)) return;
  const token = tokenOf(CatName);
  if (!token) return;
  emote(token, '🙀');
  hopOffDesk(token, actor, () => { actor.nextDecisionAt = Date.now() + CatAfterEvictionMs; });
}

function settleCat(token, spot) {
  token.classList.toggle('napping', spot.doing === 'nap');
  token.classList.toggle('loafing', spot.doing === 'loaf');
  token.classList.toggle('grooming', spot.doing === 'groom');
  token.dataset.activityText = spot.text;
  setBubble(token, spot.emote, spot.text);
  emote(token, spot.emote);
}

// ---------------------------------------------------------------- Dance party

const celebration = { initialised: false, seenDone: new Set(), lastGreenAt: 0, timer: null };

function resetCelebrations() {
  celebration.initialised = false;
  celebration.seenDone = new Set();
  celebration.lastGreenAt = 0;
}

/** Parties for news that arrives while the board is open (not for history already on screen). */
function celebrateNews(model) {
  const done = model.tickets.filter((t) => t.status === 'done');
  const failures = model.checks.failures;
  const lastFailureAt = failures.at(-1)?.ts ?? 0;
  const greenAfterFailure = lastFailureAt ? model.checks.runs.find((c) => c.ts > lastFailureAt && !c.blocked) : null;

  if (!celebration.initialised) {
    celebration.initialised = true;
    done.forEach((t) => celebration.seenDone.add(t.key));
    celebration.lastGreenAt = greenAfterFailure?.ts ?? 0;
    return;
  }
  const delivered = done.filter((t) => !celebration.seenDone.has(t.key));
  delivered.forEach((t) => celebration.seenDone.add(t.key));
  if (delivered.length) {
    const first = delivered[0];
    throwParty(delivered.length === 1 ? `🎉 ${first.key} delivered: ${shorten(first.title, 40)}` : `🎉 ${delivered.length} tickets delivered!`);
  }
  if (greenAfterFailure && greenAfterFailure.ts > celebration.lastGreenAt) {
    celebration.lastGreenAt = greenAfterFailure.ts;
    throwParty('✅ The build is green again!');
  }
}

function throwParty(message) {
  if (!floorEl?.isConnected) return;
  const banner = floorEl.querySelector('.party-banner');
  banner.textContent = message;
  floorEl.classList.add('party');
  rainConfetti(floorEl.querySelector('.confetti'));
  const notes = ['🎵', '🎶', '✨', '🥳'];
  [...floorEl.querySelectorAll('.token')].forEach((token, i) => {
    token.classList.add('dancing', 'happy');
    token.classList.remove('napping');
    setTimeout(() => emote(token, notes[i % notes.length]), 200 + i * 150);
  });
  clearTimeout(celebration.timer);
  celebration.timer = setTimeout(() => {
    floorEl?.classList.remove('party');
    for (const token of floorEl?.querySelectorAll('.token') ?? []) {
      token.classList.remove('dancing');
      if (!token.dataset.greeting) token.classList.remove('happy');
    }
  }, PartyMs);
}

function rainConfetti(layer) {
  layer.innerHTML = '';
  for (let i = 0; i < ConfettiPieces; i += 1) {
    const piece = document.createElement('span');
    piece.className = 'confetti-piece';
    piece.style.left = `${Math.random() * 100}%`;
    piece.style.background = confettiColors[i % confettiColors.length];
    piece.style.animationDelay = `${(Math.random() * 1.8).toFixed(2)}s`;
    piece.style.animationDuration = `${(3 + Math.random() * 2.5).toFixed(2)}s`;
    piece.style.setProperty('--drift', `${(Math.random() * 16 - 8).toFixed(1)}cqw`);
    piece.style.setProperty('--spin', `${Math.round(360 + Math.random() * 720)}deg`);
    layer.append(piece);
  }
  setTimeout(() => { layer.innerHTML = ''; }, PartyMs);
}

// ---------------------------------------------------------------- Rooms, lamps and lighting

function updateRoomState(root, model, layout) {
  const lastFailure = model.checks.failures.at(-1);
  const alarm = lastFailure && model.now - lastFailure.ts < AlarmWindowMs;
  root.querySelector('.ci-rack').classList.toggle('alarm', Boolean(alarm));
  root.querySelector('.ci-label').textContent = alarm ? '🚨 build broke!' : `✅ ${model.checks.turnsChecked} checks`;

  const active = model.tickets.filter((t) => t.status === 'progress' || t.status === 'review' || t.status === 'todo');
  root.querySelector('.whiteboard').innerHTML = active.length
    ? active.slice(0, 6).map((t) => `<span class="postit" data-action="open-ticket" data-ticket="${t.key}" title="${escapeHtml(t.title)}">${t.key}</span>`).join('')
    : '<span class="whiteboard-empty">sprint goal ✿</span>';

  const hour = new Date(model.now).getHours();
  const night = hour >= 19 || hour < 7;
  const floor = root.querySelector('.floor');
  floor.classList.toggle('night', night);
  floor.classList.toggle('evening', hour >= 17 && hour < 19);

  for (const deskEl of root.querySelectorAll('.desk-set')) {
    const owner = layout.owners[deskEl.dataset.seat];
    const status = owner ? model.agents[owner]?.status : null;
    const busy = status === 'working' || status === 'thinking';
    deskEl.classList.toggle('on', busy);
    deskEl.classList.toggle('lamp-on', busy || night);
    const member = owner ? model.memberByName[owner] : null;
    if (member) {
      deskEl.style.setProperty('--skin', skinToneOf(member.persona));
      deskEl.style.setProperty('--sleeve', sleeveOf(member.persona));
    }
  }
  root.querySelector('.floor-clock').textContent = `${night ? '🌙' : '☀️'} ${timeOfDay(model.now)}`;
}

function skeleton(model, layout) {
  const lead = model.memberByName[model.mainAgent];
  const leadName = lead?.persona.nickname ?? 'the lead';
  const leadRoom = lead ? `${escapeHtml(leadName)}'s office` : 'Lead office';
  const reviewRoom = layout.reviewer ? 'Review & CI corner' : 'CI corner';

  const at = (u, v, w, html, cls = '') => {
    const [sx, sy] = isoProject(u, v);
    const z = cls.includes('pendant') ? 950 : cls.includes('wall-item') ? 45 : isoZ(u, v);
    return `<div class="item ${cls}" style="left:${sx.toFixed(2)}%;top:${sy.toFixed(2)}%;--w:${w};z-index:${z}">${html}</div>`;
  };
  const wallSign = (u, v, dz, wall, text) => {
    const [px, py] = isoPx(u, v);
    const sx = (px / ISO.vw) * 100;
    const sy = ((py - dz) / ISO.vh) * 100;
    return `<span class="wall-sign wall-sign-${wall}" style="left:${sx.toFixed(2)}%;top:${sy.toFixed(2)}%">${text}</span>`;
  };
  const [wbX, wbY] = isoProject(39.5, 0.5);
  const [ciX, ciY] = isoProject(94, 56);
  const ciZ = isoZ(94, 56);
  const openDesks = layout.deskSpots.map(([u, v], i) => deskSet(u, v, `desk-${i + 1}`)).join('');

  return `
    <section class="view floor-view">
      <header class="view-head">
        <div>
          <h2>🗺️ Office Floor</h2>
          <p>Busy agents sit at their desks; the rest take it easy around the office. Rest your mouse somewhere and someone will come say hi. Click to greet, double-click for a terminal.</p>
        </div>
        <button class="button party-button" id="party-button" title="Throw a dance party">🎉 Party!</button>
      </header>
      <p class="floor-hint">← Swipe to look around the office →</p>
      <div class="floor-scroll">
      <div class="floor iso-floor">
        ${isoStageSvg()}

        <!-- Room name boards mounted flush on the 3D walls -->
        ${wallSign(0.8, 19, 64, 'nw', leadRoom)}
        ${wallSign(39.5, 0.8, 97, 'ne', 'Whiteboard room')}
        ${wallSign(73.5, 0.8, 66, 'ne', 'Lounge')}
        ${wallSign(0.8, 74, 66, 'nw', 'Open office')}
        ${wallSign(79.5, 49.6, 16, 'ne', reviewRoom)}

        <div class="whiteboard" style="left:${wbX.toFixed(2)}%;top:${(wbY - 5.2).toFixed(2)}%"></div>

        <div class="ci-corner" style="left:${ciX.toFixed(2)}%;top:${ciY.toFixed(2)}%;z-index:${ciZ}">
          <div class="ci-rack">
            <span class="ci-rack-top" aria-hidden="true"></span>
            <span class="ci-rack-side" aria-hidden="true"></span>
            <span class="ci-rack-front"><span class="ci-light"></span><span class="ci-light"></span><span class="ci-light"></span></span>
          </div>
          <span class="ci-label"></span>
        </div>

        <div class="decor">
          ${at(5.5, 20, 3.6, furniture.cabinet())}
          ${at(4, 35, 3.8, furniture.plant('tall'))}
          ${at(20, 1, 3.8, furniture.frame('#fecdd3'), 'wall-item')}
          ${at(6.5, 30, 4.8, furniture.armchair('#f9c79a'))}
          ${at(29.5, 35, 3.4, furniture.plant('round'))}
          ${at(49, 1, 3.0, furniture.clock(), 'wall-item')}
          ${at(60, 13, 8.2, furniture.coffeeBar())}
          ${at(71.5, 33.5, 13.5, furniture.sofa('#f4a6b8'))}
          ${at(72.5, 24, 6.2, furniture.roundTable())}
          ${at(84, 13, 7.6, furniture.tvConsole())}
          ${at(89, 24, 5.2, furniture.beanbag('#c4b5fd'))}
          ${at(94, 34, 5.2, furniture.beanbag('#a7f3d0'))}
          ${at(55.5, 35, 4.0, furniture.plant('monstera'))}
          ${at(96.5, 17, 3.2, furniture.floorLamp('#ffe8b0'))}
          ${at(55.5, 21, 3.2, furniture.floorLamp('#fbcfe8'))}
          ${at(23.5, 29, 3.0, furniture.floorLamp('#ffe8b0'))}
          ${at(68.5, 57, 6.4, furniture.bookshelf())}
          ${at(68.5, 92, 3.2, furniture.waterCooler())}
          ${at(4, 57, 4.0, furniture.plant('monstera'))}
          ${at(4, 94, 3.6, furniture.plant('round'))}
          ${at(93, 88, 5.4, furniture.armchair('#9ad0c2'))}
          ${at(76, 94, 3.2, furniture.plant('cactus'))}
          ${at(8, 46.8, 2.8, furniture.catBowl())}
          ${at(96, 62, 3.0, furniture.floorLamp('#d9f99d'))}
          ${at(33, 33, 4.6, furniture.armchair('#c4b5fd'))}
          ${at(47, 33, 4.6, furniture.armchair('#c4b5fd'))}
          ${[[21.5, 57], [40.5, 57], [21.5, 80], [40.5, 80]].map(([u, v]) => at(u, v, 2.4, furniture.pendant(), 'pendant')).join('')}
        </div>

        <div class="desks-layer">
          ${deskSet(...fixedSpots.main, 'main')}
          ${openDesks}
          ${layout.reviewer ? deskSet(...fixedSpots.review, 'review') : ''}
        </div>

        <span class="floor-clock"></span>
        <div class="floor-tokens"></div>
        <div class="confetti" aria-hidden="true"></div>
        <div class="party-banner" role="status" aria-live="polite"></div>
      </div>
      </div>
    </section>`;
}

/** Builds the 3D isometric architectural diorama SVG: plinth, textured floors, rugs, 3D walls, windows & sunbeams. */
function isoStageSvg() {
  const pt = (u, v, dz = 0) => {
    const [x, y] = isoPx(u, v);
    return `${x.toFixed(1)},${(y - dz).toFixed(1)}`;
  };
  const quad = (u1, v1, u2, v2, dz = 0) => `${pt(u1, v1, dz)} ${pt(u2, v1, dz)} ${pt(u2, v2, dz)} ${pt(u1, v2, dz)}`;
  const wallBox = (u1, v1, u2, v2, h, { top = '#f7efe4', sw = '#e6d6c2', se = '#d1beaa', stroke = '#c2ad96' } = {}) => `
    <g class="iso-wall">
      <polygon points="${pt(u1, v2, h)} ${pt(u2, v2, h)} ${pt(u2, v2, 0)} ${pt(u1, v2, 0)}" fill="${sw}" stroke="${stroke}" stroke-width="0.9" stroke-linejoin="round"/>
      <polygon points="${pt(u2, v1, h)} ${pt(u2, v2, h)} ${pt(u2, v2, 0)} ${pt(u2, v1, 0)}" fill="${se}" stroke="${stroke}" stroke-width="0.9" stroke-linejoin="round"/>
      <polygon points="${quad(u1, v1, u2, v2, h)}" fill="${top}" stroke="${stroke}" stroke-width="0.9" stroke-linejoin="round"/>
    </g>`;

  const backWallH = 114;
  const plinthH = 30;
  const windows = [[4, 21], [57, 70], [77, 94]]; // meeting room back wall holds the whiteboard
  const doorways = [[20, 40], [40, 40], [66, 40], [20, 49], [55, 49], [86, 49]];

  return `
    <svg class="iso-stage" viewBox="0 0 ${ISO.vw} ${ISO.vh}" aria-hidden="true">
      <defs>
        <filter id="iso-drop" x="-10%" y="-10%" width="120%" height="130%">
          <feGaussianBlur stdDeviation="16"/>
        </filter>
        <linearGradient id="iso-wall-ne" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="#f7efe5"/><stop offset="1" stop-color="#e7d9c6"/>
        </linearGradient>
        <linearGradient id="iso-wall-nw" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="#e9dbc8"/><stop offset="1" stop-color="#d5c1a9"/>
        </linearGradient>
        <linearGradient id="iso-sky-day" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="#bae6fd"/><stop offset="1" stop-color="#f0f9ff"/>
        </linearGradient>
        <linearGradient id="iso-sky-night" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="#312e81"/><stop offset="1" stop-color="#6366f1"/>
        </linearGradient>
        <linearGradient id="iso-sunbeam" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="#fff8d6" stop-opacity="0.58"/><stop offset="1" stop-color="#fff8d6" stop-opacity="0"/>
        </linearGradient>
        <!-- Isometric floor patterns projected with matrix(1, 0.5, -1, 0.5, 0, 0) -->
        <pattern id="pat-lead" width="24" height="24" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="24" height="24" fill="#f4c7a8"/>
          <path d="M0 0 L12 12 L0 24 M12 0 L24 12 L12 24" fill="none" stroke="#eab48e" stroke-width="4.5"/>
        </pattern>
        <pattern id="pat-meeting" width="16" height="16" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="16" height="16" fill="#e8defa"/>
          <circle cx="8" cy="8" r="1.4" fill="rgba(120,90,200,0.22)"/>
        </pattern>
        <pattern id="pat-lounge" width="44" height="16" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="44" height="16" fill="#f1d9b4"/>
          <line x1="0" y1="15.5" x2="44" y2="15.5" stroke="#e4c596" stroke-width="1"/>
          <line x1="22" y1="0" x2="22" y2="16" stroke="rgba(150,100,50,0.12)" stroke-width="1"/>
        </pattern>
        <pattern id="pat-open" width="18" height="44" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="18" height="44" fill="#f3e3c8"/>
          <line x1="17.5" y1="0" x2="17.5" y2="44" stroke="#e5cda7" stroke-width="1"/>
          <line x1="0" y1="22" x2="18" y2="22" stroke="rgba(150,100,50,0.08)" stroke-width="1"/>
        </pattern>
        <pattern id="pat-review" width="14" height="14" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="14" height="14" fill="#cfe9d9"/>
          <circle cx="7" cy="7" r="1.2" fill="rgba(40,110,80,0.2)"/>
        </pattern>
        <pattern id="pat-hall" width="22" height="22" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="22" height="22" fill="#ece4d8"/>
          <path d="M22 0 L0 0 0 22" fill="none" stroke="rgba(90,70,50,0.08)" stroke-width="1"/>
        </pattern>
        <pattern id="pat-rug-lounge" width="14" height="14" patternUnits="userSpaceOnUse" patternTransform="matrix(1 0.5 -1 0.5 0 0)">
          <rect width="14" height="14" fill="#ffd6e0"/>
          <rect width="7" height="14" fill="#ffe9d2"/>
        </pattern>
      </defs>

      <!-- Floating diorama shadow -->
      <polygon points="${quad(0, 0, 100, 100, -48)}" fill="rgba(68, 42, 102, 0.24)" filter="url(#iso-drop)"/>

      <!-- 3D Floor slab plinth (SW and SE cutaway edges) -->
      <polygon points="${pt(0, 100, 0)} ${pt(100, 100, 0)} ${pt(100, 100, -plinthH)} ${pt(0, 100, -plinthH)}" fill="#d8c6b1" stroke="#b9a48c" stroke-width="1"/>
      <polygon points="${pt(100, 0, 0)} ${pt(100, 100, 0)} ${pt(100, 100, -plinthH)} ${pt(100, 0, -plinthH)}" fill="#bfa991" stroke="#a69078" stroke-width="1"/>

      <!-- Floor base -->
      <polygon points="${quad(0, 0, 100, 100)}" fill="#e9dfd1"/>

      <!-- Textured isometric rooms -->
      <polygon class="iso-room" points="${quad(1, 1, 26, 40)}" fill="url(#pat-lead)"/>
      <polygon class="iso-room" points="${quad(27, 1, 52, 40)}" fill="url(#pat-meeting)"/>
      <polygon class="iso-room" points="${quad(53, 1, 99, 40)}" fill="url(#pat-lounge)"/>
      <polygon class="iso-room" points="${quad(1, 40, 99, 49)}" fill="url(#pat-hall)"/>
      <polygon class="iso-room" points="${quad(1, 49, 72, 99)}" fill="url(#pat-open)"/>
      <polygon class="iso-room" points="${quad(73, 49, 99, 99)}" fill="url(#pat-review)"/>

      <!-- Hallway runner & room rugs -->
      <polygon points="${quad(3, 42.4, 97, 46.6)}" fill="#c58484" stroke="#e9b7b7" stroke-width="3" opacity="0.88"/>
      <polygon points="${quad(5, 22, 22, 36)}" fill="#fff1e0" stroke="#f7caa4" stroke-width="4" opacity="0.85"/>
      <polygon points="${quad(61, 24, 85, 37)}" fill="url(#pat-rug-lounge)" stroke="#ffb8cb" stroke-width="3.5" opacity="0.92"/>
      <polygon points="${quad(79, 75, 97, 92)}" fill="#e7f7ee" stroke="#b3dec4" stroke-width="4" opacity="0.88"/>

      <!-- Back 3D exterior walls (NW along u=0 and NE along v=0) -->
      ${wallBox(-1.8, -1.8, 0.8, 100, backWallH, { top: '#f6eee3', sw: '#d9c6af', se: 'url(#iso-wall-nw)', stroke: '#c4b099' })}
      ${wallBox(0.8, -1.8, 100, 0.8, backWallH, { top: '#faf3ea', sw: 'url(#iso-wall-ne)', se: '#ccb8a1', stroke: '#c4b099' })}
      <!-- Baseboard trim along back walls -->
      <polyline points="${pt(0.8, 100, 0)} ${pt(0.8, 0.8, 0)} ${pt(100, 0.8, 0)}" fill="none" stroke="#c8b49d" stroke-width="4" stroke-linejoin="round"/>

      <!-- 3D Recessed Windows & Sunbeams on the NE back wall -->
      ${windows.map(([u1, u2]) => `
        <g class="iso-window">
          <polygon points="${pt(u1, 0.8, 92)} ${pt(u2, 0.8, 92)} ${pt(u2, 0.8, 28)} ${pt(u1, 0.8, 28)}" fill="#ffffff" stroke="#d5c3ad" stroke-width="2"/>
          <polygon class="iso-window-glass" points="${pt(u1 + 0.7, 0.8, 88)} ${pt(u2 - 0.7, 0.8, 88)} ${pt(u2 - 0.7, 0.8, 32)} ${pt(u1 + 0.7, 0.8, 32)}" fill="url(#iso-sky-day)"/>
          <line x1="${isoPx((u1 + u2) / 2, 0.8)[0]}" y1="${isoPx((u1 + u2) / 2, 0.8)[1] - 88}" x2="${isoPx((u1 + u2) / 2, 0.8)[0]}" y2="${isoPx((u1 + u2) / 2, 0.8)[1] - 32}" stroke="#fff" stroke-width="3"/>
          <polygon points="${pt(u1 - 0.3, 0.8, 28)} ${pt(u2 + 0.3, 0.8, 28)} ${pt(u2 + 0.3, 2.2, 28)} ${pt(u1 - 0.3, 2.2, 28)}" fill="#faf3ea" stroke="#d5c3ad" stroke-width="1"/>
          <polygon class="sunbeam" points="${pt(u1 + 0.7, 1, 28)} ${pt(u2 - 0.7, 1, 28)} ${pt(u2 - 2, 28, 0)} ${pt(u1 - 1, 28, 0)}" fill="url(#iso-sunbeam)"/>
        </g>`).join('')}

      <!-- Cutaway 3D interior partition walls (sleek half-height so agents stay visible) -->
      ${wallBox(25.8, 0.8, 27.2, 40, 50, { top: '#f6eee3', sw: '#d9c6af', se: '#e3d3bf' })}
      ${wallBox(51.8, 0.8, 53.2, 40, 50, { top: '#f6eee3', sw: '#d9c6af', se: '#e3d3bf' })}

      <!-- Hallway north knee-wall (v=40) with doorway gaps at u=20, 40, 66 -->
      ${wallBox(0.8, 39.4, 16.5, 40.6, 28)}
      ${wallBox(23.5, 39.4, 36.5, 40.6, 28)}
      ${wallBox(43.5, 39.4, 62.5, 40.6, 28)}
      ${wallBox(69.5, 39.4, 99.5, 40.6, 28)}

      <!-- Hallway south knee-wall (v=49) with doorway gaps at u=20, 55, 86 -->
      ${wallBox(0.8, 48.4, 16.5, 49.6, 28)}
      ${wallBox(23.5, 48.4, 51.5, 49.6, 28)}
      ${wallBox(58.5, 48.4, 82.5, 49.6, 28)}
      ${wallBox(89.5, 48.4, 99.5, 49.6, 28)}

      <!-- Open office / Review & CI divider -->
      ${wallBox(71.8, 49.6, 73.2, 99, 34, { top: '#f6eee3', sw: '#d9c6af', se: '#e3d3bf' })}

      <!-- Doorway floor thresholds -->
      ${doorways.map(([u, v]) => `<polygon points="${quad(u - 3.3, v - 0.8, u + 3.3, v + 0.8)}" fill="#dfcfb9" stroke="#cbb89f" stroke-width="0.8"/>`).join('')}
    </svg>`;
}

/** A 3D isometric desk with monitor, keyboard, lamp, and swivel chair, centred on an agent's spot. */
function deskSet(u, v, seat) {
  const extras = ['☕', '🪴', '🧸', '🍪', '📒', '🎧'];
  const extra = extras[hashOf(seat) % extras.length];
  const [sx, sy] = isoProject(u, v);
  const z = isoZ(u, v);
  return `
    <div class="desk-set" data-seat="${seat}" style="left:${sx.toFixed(2)}%;top:${sy.toFixed(2)}%;--z-back:${z - 5};--z-front:${z + 5};--z-rig:${z + 7};--z-monitor:${z + 8}">
      <span class="chair" aria-hidden="true">${furniture.officeChair(seat)}</span>
      <span class="desk-top">
        ${furniture.deskBase()}
        <span class="keyboard" aria-hidden="true"></span>
        <span class="desk-extra">${extra}</span>
        <span class="desk-lamp">${furniture.deskLamp()}</span>
      </span>
      <span class="desk-rig" aria-hidden="true"><span class="forearm forearm-l"><span class="hand"></span></span><span class="forearm forearm-r"><span class="hand"></span></span></span>
      <span class="desk-monitor" aria-hidden="true"><span class="monitor"><span class="ide"><span class="ide-tree"></span><span class="ide-gutter"></span><span class="ide-code"><i></i><i></i><i></i><i></i><i></i><i></i><span class="ide-cursor"></span></span></span></span></span>
    </div>`;
}
