// Deterministic API answers for the layout audit (ADR 0036). Shapes mirror the DTO interfaces in
// src/web/src/app/features/**/models; update them in the same change as a model.
// Pure data, no I/O: `fixtureFor` maps a request (and a scenario) to { status, body } or null.
// A scenario is { run: 'review' | 'planReady' | 'running' | 'clarify' | 'none', stage }: what state the planning run is in
// ('none': the project has no run yet, so the Documents tab offers Start planning).

export const projectId = '11111111-1111-4111-8111-111111111111';
export const runId = '22222222-2222-4222-8222-222222222222';
export const documentId = '33333333-3333-4333-8333-333333333333';
const timestamp = '2026-11-30T09:00:00Z';

const document = {
  id: documentId,
  projectId,
  fileName: 'functional-requirements.pdf',
  source: 'Uploaded',
  format: 'Pdf',
  sizeBytes: 482_113,
  status: 'Ready',
  processingAttempts: 1,
  chunkCount: 42,
  failure: null,
  createdAt: timestamp,
  updatedAt: timestamp,
};

const projectDetail = {
  id: projectId,
  name: 'Customer onboarding portal',
  durationWeeks: 24,
  createdAt: timestamp,
  updatedAt: timestamp,
  documents: [document],
};

const projectSummary = {
  id: projectId,
  name: projectDetail.name,
  durationWeeks: projectDetail.durationWeeks,
  documentCount: 1,
  createdAt: timestamp,
  updatedAt: timestamp,
};

const projectRules = {
  maxNameLength: 100,
  minDurationWeeks: 1,
  maxDurationWeeks: 104,
  maxFileBytes: 10_485_760,
  acceptedFileExtensions: ['.txt', '.md', '.pdf', '.docx', '.pptx'],
  maxChunksPerDocument: 200,
};

// The last action of the (only) project row: Delete, after Edit (project-table deleteLabel).
const lastProjectRowAction = `Delete project ${projectDetail.name}`;

const blueprintStage = 'DesigningBlueprint';
const planStage = 'ReviewingRisks';
const reviewScenario = { run: 'review', stage: blueprintStage };

// How the run was scoped (team-planning-scope plan section 3): the mode, and the team names when the mode is Teams.
// A long team name checks that the scope line wraps.
const planningScope = { mode: 'Teams', teamIds: ['team-platform', 'team-data'], teamNames: ['Platform team', 'Data and integration engineering team'] };

const runStates = {
  review: { status: 'AwaitingBlueprintReview', stage: blueprintStage },
  planReady: { status: 'PlanReady', stage: planStage },
  clarify: { status: 'NeedsClarification', stage: 'CheckingScope' },
};

// What the Intake checker asked (ADR 0053): the model's words, one long enough to wrap at 320 px.
const clarification = {
  summary: 'The documents describe a company history and a hiring plan, but no product or system to build.',
  questions: [
    'Which system or product should be built, and for whom?',
    'Which business processes must the system support, for example onboarding of new customers across several regional offices?',
    'Are there technologies the team is required to use?',
  ],
};

function runFor(scenario) {
  const state = scenario.run === 'running' ? { status: 'Running', stage: scenario.stage } : runStates[scenario.run];
  return {
    runId,
    projectId,
    ...state,
    chunksAnalysed: 42,
    chunkTotal: 42,
    failure: null,
    canRetry: false,
    warnings: [],
    clarification: scenario.run === 'clarify' ? clarification : null,
    createdAt: timestamp,
    updatedAt: timestamp,
    scope: planningScope,
  };
}

const longPath = 'azure/architecture/patterns/competing-consumers-with-a-very-long-pattern-name/implementation-considerations';
const references = [
  {
    sourceName: 'MicrosoftLearn',
    sourceDisplayName: 'Microsoft Learn',
    title: 'Competing Consumers pattern: enable multiple concurrent consumers to process messages received on the same messaging channel',
    url: `https://learn.microsoft.com/${longPath}`,
  },
  {
    sourceName: 'MicrosoftLearn',
    sourceDisplayName: 'Microsoft Learn',
    title: 'Overview of ASP.NET Core',
    url: 'https://learn.microsoft.com/aspnet/core/introduction-to-aspnet-core',
  },
];

const usage = (agentName, agentDisplayName) => ({
  agentName,
  agentDisplayName,
  sources: [
    { sourceName: 'MicrosoftLearn', sourceDisplayName: 'Microsoft Learn', calls: 6, refused: 1, failed: 0, unavailable: false },
  ],
});

/** The live calls of the running state: every status and refusal wording, with a long target. */
function externalCalls(agentName, agentDisplayName, stage) {
  const base = {
    runId,
    stage,
    agentName,
    agentDisplayName,
    sourceName: 'MicrosoftLearn',
    sourceDisplayName: 'Microsoft Learn',
    refusal: null,
  };
  const search = { toolName: 'microsoft_docs_search', toolKind: 'Search' };
  const fetch = { toolName: 'microsoft_docs_fetch', toolKind: 'Fetch' };
  return [
    { ...base, ...search, callNumber: 1, status: 'Done', target: 'Azure Service Bus queues, topics and competing consumers for high volume onboarding events' },
    { ...base, ...fetch, callNumber: 2, status: 'Running', target: `learn.microsoft.com/${longPath}` },
    { ...base, ...fetch, callNumber: 3, status: 'Refused', refusal: 'UrlNotAllowed', target: 'unlisted-host.example.com/a/very/long/path/that/is/not/allowed/by/the/allow-list' },
    { ...base, ...search, callNumber: 4, status: 'Failed', target: 'PostgreSQL logical replication' },
    { ...base, ...search, callNumber: 5, status: 'TimedOut', target: 'Angular signals' },
  ];
}

const origins = ['Mandated', 'Preferred', 'PoolAligned', 'Recommended'];
const layers = ['Frontend', 'Backend', 'Database', 'Messaging', 'Hosting', 'Testing', 'Security', 'Observability'];

/** 30 technology rows, with every origin, a gap row, and one row that replaces another choice. */
export function blueprintChoices() {
  return Array.from({ length: 30 }, (_, i) => {
    const technology = `Technology ${String(i + 1).padStart(2, '0')} with a longer product name`;
    const origin = origins[i % origins.length];
    return {
      layer: `${layers[i % layers.length]} ${Math.floor(i / layers.length) + 1}`,
      technology,
      skillName: `Skill ${String(i + 1).padStart(2, '0')}`,
      origin,
      poolHolderCount: i % 5 === 4 ? 0 : (i % 4) + 1,
      potentialGap: i % 5 === 4,
      rationale: `Chosen because the requirements ask for it (item ${i + 1}).`,
      evidence: [
        {
          evidenceId: `e${i + 1}`,
          quote: `The system shall support capability ${i + 1}.`,
          documentName: document.fileName,
          location: `Section ${Math.floor(i / 3) + 1}`,
        },
      ],
      replaces:
        i === 7 ? { technology: 'Previous choice', origin: 'Recommended', mandatedSwapConfirmed: false } : null,
      references: i % 6 === 0 ? [references[0]] : [],
    };
  });
}

const blueprint = {
  runId,
  status: 'AwaitingBlueprintReview',
  approvedAt: null,
  choices: blueprintChoices(),
  discussionLimits: { maxTurns: 8, maxMessageCharacters: 500 },
  externalTools: usage('SolutionArchitect', 'Solution Architect'),
  citedPages: references,
};

const memberSkills = [
  ['.NET', 5],
  ['Angular', 4],
  ['PostgreSQL', 3],
  ['Azure', 3],
  ['TypeScript', 4],
];

// Teams of the resource pool (TeamResponse). Members 0-2 are in the first team, 3-4 in the second, 5-7 have no team;
// the third team is empty.
const teamDefinitions = [
  { id: '77777777-7777-4777-8777-777777777771', name: 'Platform team', memberIndexes: [0, 1, 2] },
  { id: '77777777-7777-4777-8777-777777777772', name: 'Data and integration engineering team', memberIndexes: [3, 4] },
  { id: '77777777-7777-4777-8777-777777777773', name: 'Design guild', memberIndexes: [] },
];
const teamOf = (index) => teamDefinitions.find((team) => team.memberIndexes.includes(index)) ?? null;

const members = Array.from({ length: 8 }, (_, i) => ({
  id: `44444444-4444-4444-8444-44444444444${i}`,
  name: `Team member ${i + 1}`,
  weeklyCapacityHours: 32 + (i % 3) * 4,
  yearsOfExperience: i % 3 === 2 ? null : 3 + i,
  teamId: teamOf(i)?.id ?? null,
  teamName: teamOf(i)?.name ?? null,
  skills: memberSkills
    .slice(0, 2 + (i % 4))
    .map(([name, proficiency], index) => ({ name, proficiency, yearsOfExperience: index % 2 === 0 ? 2 + index : null })),
}));

const teams = teamDefinitions.map(({ id, name, memberIndexes }) => ({ id, name, memberCount: memberIndexes.length }));

const memberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 1,
  minimumProficiency: 1,
  maximumProficiency: 5,
  minimumYearsOfExperience: 0,
  maximumYearsOfExperience: 60,
  maxTeamNameLength: 100,
};

const aliasGroups = [
  {
    id: '55555555-5555-4555-8555-555555555551',
    canonicalName: 'JavaScript',
    aliases: ['JS', 'Javascript'],
    status: 'Confirmed',
  },
  {
    id: '55555555-5555-4555-8555-555555555552',
    canonicalName: 'PostgreSQL',
    aliases: ['Postgres'],
    status: 'Suggested',
  },
];

const poolSkills = {
  skills: [
    ...memberSkills.map(([name]) => ({ name, holderCount: 3, aliasGroupId: null, aliases: [] })),
    { name: 'JavaScript', holderCount: 2, aliasGroupId: aliasGroups[0].id, aliases: ['JS', 'Javascript'] },
  ],
};

// `retry` keeps the browser from reconnecting after the canned stream ends, so lines stay on screen.
const sseRetryMs = 3_600_000;
const sseEvent = (name, data) => `event: ${name}\ndata: ${JSON.stringify(data)}\n\n`;
const sse = (...events) => ({
  status: 200,
  contentType: 'text/event-stream',
  body: `retry: ${sseRetryMs}\n\n${events.map(([name, data]) => sseEvent(name, data)).join('')}`,
});

/** The run stream: the saved state, then (running only) the external calls of the stage. */
function runEvents(scenario) {
  const events = [['progress', runFor(scenario)]];
  if (scenario.run === 'running') {
    const [agentName, agentDisplayName] =
      scenario.stage === planStage ? ['RiskReviewer', 'Risk reviewer'] : ['SolutionArchitect', 'Solution Architect'];
    events.push(...externalCalls(agentName, agentDisplayName, scenario.stage).map((call) => ['external-call', call]));
  }
  return sse(...events);
}

// The swap dialog (ADR 0054): the layer opened, and a reply that uses up the last turn of the conversation.
export const swapLayer = 'Backend 1';
const swapSuggestions = {
  suggestions: [
    {
      technology: 'Spring Boot with Kotlin and the reactive web stack',
      skillName: 'Kotlin',
      reason: 'Keeps the JVM ecosystem while giving the team a lighter, more concise language than Java for the onboarding services.',
      poolHolderCount: 2,
    },
    {
      technology: 'Go with the Gin web framework and structured logging',
      skillName: 'Go',
      reason: 'A small static binary and fast start-up suit containers, but nobody in the pool holds it yet.',
      poolHolderCount: 0,
    },
    { technology: 'Node.js', skillName: 'TypeScript', reason: 'Shares the language of the Angular frontend.', poolHolderCount: 1 },
  ],
  remainingTurns: 0,
  maxMessageCharacters: 500,
};

// The discussion dialog (ADR 0055), shapes from plan §3.4 and §3.6 (not yet in planning.model.ts when written):
// two proposed changes (one with 0 holders and a gap), one Mandated layer left out, and the last turn used up.
export const discussionMessage = 'Why was this technology chosen? We cannot use it, so what else would fit our team?';
const discussionLayers = blueprint.choices.filter((choice) => ['Backend 1', 'Messaging 1'].includes(choice.layer));
const discussionCurrent = (layer) => discussionLayers.find((choice) => choice.layer === layer).technology;
const blueprintDiscussion = {
  answer:
    'The requirements ask for scalable processing of onboarding events, which is why these choices were proposed. ' +
    'Two alternatives are below; the Frontend choice is Mandated by your requirements, so it is left as it is.',
  proposedChanges: [
    {
      layer: 'Backend 1',
      currentTechnology: discussionCurrent('Backend 1'),
      technology: 'Azure Container Apps with a managed ingress and revision based rollouts',
      skillName: 'Azure',
      reason: 'Runs containers without managing a cluster, and three people in the pool already hold the skill.',
      poolHolderCount: 3,
      originIfAccepted: 'PoolAligned',
      potentialGap: false,
    },
    {
      layer: 'Messaging 1',
      currentTechnology: discussionCurrent('Messaging 1'),
      technology: 'Apache Pulsar with geo-replication across the regional offices',
      skillName: 'Pulsar',
      reason: 'Fits the multi-region onboarding events, but nobody in the pool holds it yet.',
      poolHolderCount: 0,
      originIfAccepted: 'Recommended',
      potentialGap: true,
    },
  ],
  mandatedLayersLeftOut: ['Frontend 1'],
  remainingTurns: 0,
  maxMessageCharacters: 500,
};

const sum = (values) => values.reduce((total, value) => total + value, 0);
const round1 = (value) => Math.round(value * 10) / 10;
const assignedHours = (task) => sum(task.assignments.map((assignment) => assignment.hours));

function task(taskId, title, layer, skillName, storyId, estimatedHours, assignee, dependsOn = []) {
  return {
    taskId,
    title,
    layer,
    skillName,
    minimumProficiency: 3,
    estimatedHours,
    dependsOn,
    assignments: assignee ? [{ memberId: assignee.id, memberName: assignee.name, hours: estimatedHours }] : [],
    unassignedReason: assignee ? null : 'NoQualifiedMember',
    pinnedMemberId: null,
    pinnedMemberName: null,
    storyId,
    epicId: 'E1',
    status: assignee ? 'Assigned' : 'SkillGap',
  };
}

const planTasks = [
  task('T1', 'Build the onboarding form', 'Frontend', 'Angular', 'S1.1', 16, members[0]),
  task('T2', 'Expose the onboarding API', 'Backend', '.NET', 'S1.1', 24, members[1], ['T1']),
  task('T3', 'Model the customer tables', 'Database', 'PostgreSQL', 'S1.2', 8, members[1]),
  task('T4', 'Provision the Kubernetes cluster', 'Hosting', 'Kubernetes', 'S1.2', 12, null, ['T3']),
];

function rollup(tasks) {
  const hoursOf = (status) => sum(tasks.filter((t) => t.status === status).map((t) => t.estimatedHours));
  return {
    taskCount: tasks.length,
    estimatedHours: sum(tasks.map((t) => t.estimatedHours)),
    assignedHours: sum(tasks.map(assignedHours)),
    unassignedHours: hoursOf('Unassigned'),
    skillGapHours: hoursOf('SkillGap'),
    unassignedTaskCount: tasks.filter((t) => t.status === 'Unassigned').length,
    skillGapTaskCount: tasks.filter((t) => t.status === 'SkillGap').length,
  };
}

const peopleOf = (tasks) =>
  members
    .map((member) => {
      const own = tasks.filter((t) => t.assignments.some((a) => a.memberId === member.id));
      return { memberId: member.id, memberName: member.name, assignedHours: sum(own.map(assignedHours)), ownedStoryCount: own.length ? 1 : 0 };
    })
    .filter((person) => person.assignedHours > 0);

const storyNode = (storyId, title) => {
  const tasks = planTasks.filter((t) => t.storyId === storyId);
  const people = peopleOf(tasks);
  const owner = people[0];
  return {
    storyId,
    title,
    description: null,
    isContext: false,
    owner: owner ? { memberId: owner.memberId, memberName: owner.memberName, storyHours: owner.assignedHours } : null,
    rollup: rollup(tasks),
    people,
    taskIds: tasks.map((t) => t.taskId),
  };
};

const hoursSplit = (key, label, tasks) => {
  const r = rollup(tasks);
  return { key, label, assignedHours: r.assignedHours, unassignedHours: r.unassignedHours, skillGapHours: r.skillGapHours, totalHours: r.estimatedHours };
};
const splitBy = (field) =>
  [...new Set(planTasks.map((t) => t[field]))].map((value) => hoursSplit(value, value, planTasks.filter((t) => t[field] === value)));

const planTotals = {
  epicCount: 1,
  storyCount: 2,
  ...rollup(planTasks),
};

const unassignableFinding = {
  findingId: 'U1',
  taskId: 'T4',
  taskTitle: 'Provision the Kubernetes cluster',
  skillName: 'Kubernetes',
  minimumProficiency: 3,
  unassignedReason: 'NoQualifiedMember',
  recommendation: 'Hire',
  nearestMember: null,
  narrative: 'Nobody in the pool holds Kubernetes at the level this task needs, so a hire closes the gap fastest.',
  references: [references[0]],
};

const planRisks = {
  versionId: '66666666-6666-4666-8666-666666666666',
  reviewStatus: 'Ready',
  policy: { overloadThresholdPercent: 100, bottleneckMinimumDependants: 3 },
  summary: { unassignableCount: 1, overloadedCount: 0, busFactorCount: 0, bottleneckCount: 0 },
  unassignable: [unassignableFinding],
  overloaded: [],
  busFactor: [],
  bottlenecks: [],
  externalTools: usage('RiskReviewer', 'Risk reviewer'),
  citedPages: references,
};

const memberLoad = members.map((member) => {
  const assigned = sum(planTasks.flatMap((t) => t.assignments.filter((a) => a.memberId === member.id)).map((a) => a.hours));
  const available = member.weeklyCapacityHours * projectDetail.durationWeeks;
  return {
    memberId: member.id,
    memberName: member.name,
    weeklyCapacity: member.weeklyCapacityHours,
    leaveHours: 0,
    availableHours: available,
    assignedHours: assigned,
    utilisationPercent: round1((assigned / available) * 100),
  };
});

const planVersion = {
  versionId: planRisks.versionId,
  number: 1,
  runId,
  createdAt: timestamp,
  projectWeeks: projectDetail.durationWeeks,
  basedOnVersionId: null,
  basedOnVersionNumber: null,
  isCurrent: true,
  origin: 'PlanningRun',
  restoredFromVersionNumber: null,
  estimateChange: null,
  pinChanges: null,
  appliedSuggestionId: null,
  scope: planningScope,
  policy: { capacityCeiling: 0.85, minimumSplitHours: 4, maxTaskHours: 40 },
  tasks: planTasks,
  members: memberLoad,
  totals: planTotals,
  epics: [
    {
      epicId: 'E1',
      title: 'Customer onboarding',
      description: null,
      isContext: false,
      rollup: rollup(planTasks),
      people: peopleOf(planTasks),
      stories: [storyNode('S1.1', 'Capture customer details'), storyNode('S1.2', 'Run the platform')],
    },
  ],
  filter: { q: null, assignee: null, layer: null, status: null, matchedTaskCount: planTasks.length },
  filterOptions: {
    people: members.map((member) => ({ memberId: member.id, memberName: member.name })),
    layers: [...new Set(planTasks.map((t) => t.layer))],
  },
  charts: {
    hoursByEpic: [hoursSplit('E1', 'Customer onboarding', planTasks)],
    peopleLoad: peopleOf(planTasks).map((person) => {
      const load = memberLoad.find((m) => m.memberId === person.memberId);
      return {
        memberId: person.memberId,
        memberName: person.memberName,
        assignedHours: person.assignedHours,
        availableHours: load.availableHours,
        utilisationPercent: load.utilisationPercent,
      };
    }),
    hoursByLayer: splitBy('layer'),
    hoursBySkill: splitBy('skillName'),
  },
  commentary: {
    versionId: planRisks.versionId,
    status: 'Ready',
    explanations: planTasks.map((t) => ({
      taskId: t.taskId,
      memberId: t.assignments[0]?.memberId ?? null,
      memberName: t.assignments[0]?.memberName ?? null,
      text: t.assignments.length ? 'Holds the skill and has the capacity.' : 'Nobody in the pool holds this skill.',
      skillGroupingHint: null,
    })),
    suggestions: [],
    rejected: [],
  },
  risks: planRisks,
  placeholders: [],
};

const versionSummary = {
  versionId: planVersion.versionId,
  number: 1,
  createdAt: timestamp,
  origin: 'PlanningRun',
  isCurrent: true,
  basedOnVersionNumber: null,
  restoredFromVersionNumber: null,
  estimateChange: null,
  pinChangeCount: 0,
  appliedSuggestionId: null,
  whatIfChanges: [],
  scope: planningScope,
};

const settingsLlm = {
  probe: 'Completed',
  endpoints: [
    {
      profile: 'Default',
      endpoint: 'http://localhost:4000/v1',
      model: 'claude-sonnet-4-5',
      status: 'Reachable',
      failureKind: null,
      httpStatusCode: 200,
      reason: null,
      checkedAt: timestamp,
      durationMilliseconds: 412,
    },
    {
      profile: 'Reasoning with a longer profile name',
      endpoint: 'https://llm-gateway.internal.example.com/openai/deployments/reasoning/v1',
      model: 'gpt-5-reasoning-2026-05-preview-with-a-long-model-name',
      status: 'Unreachable',
      failureKind: 'Timeout',
      httpStatusCode: null,
      reason: 'The endpoint did not answer in time.',
      checkedAt: timestamp,
      durationMilliseconds: 10_000,
    },
  ],
};

const learnTools = ['microsoft_docs_search', 'microsoft_docs_fetch'];
const settingsExternalTools = {
  probe: 'Completed',
  servers: [
    {
      name: 'MicrosoftLearn',
      displayName: 'Microsoft Learn',
      host: 'learn.microsoft.com',
      isOn: true,
      status: 'Reachable',
      reason: null,
      checkedAt: timestamp,
      agents: [
        { agentName: 'SolutionArchitect', agentDisplayName: 'Solution Architect', tools: learnTools },
        { agentName: 'RiskReviewer', agentDisplayName: 'Risk reviewer', tools: [learnTools[0]] },
      ],
      missingTools: [],
    },
    {
      name: 'InternalDocs',
      displayName: 'Internal engineering documentation portal',
      host: 'docs.engineering.internal.example.com',
      isOn: false,
      status: 'Pending',
      reason: null,
      checkedAt: null,
      agents: [],
      missingTools: [],
    },
  ],
};

const idPattern = '[0-9a-f-]{36}';
const projectUrl = `^/api/projects/${idPattern}`;
const routes = [
  ['GET', '^/api/projects$', () => [projectSummary]],
  ['GET', '^/api/projects/rules$', () => projectRules],
  ['GET', `${projectUrl}$`, () => projectDetail],
  ['GET', `${projectUrl}/documents/${idPattern}$`, () => document],
  [
    'GET',
    `${projectUrl}/documents/${idPattern}/events$`,
    () => sse(['progress', { documentId, status: 'Ready', percent: null, chunkCount: document.chunkCount, failure: null }]),
  ],
  [
    'GET',
    `${projectUrl}/planning-runs/latest$`,
    (scenario) => (scenario.run === 'none' ? { status: 404, contentType: 'application/json', body: '{}' } : runFor(scenario)),
  ],
  ['GET', `${projectUrl}/planning-runs/${idPattern}$`, (scenario) => runFor(scenario)],
  ['GET', `${projectUrl}/planning-runs/${idPattern}/blueprint$`, (scenario) => (scenario.withoutDiscussionLimits ? { ...blueprint, discussionLimits: null } : blueprint)],
  ['GET', `${projectUrl}/planning-runs/${idPattern}/events$`, (scenario) => runEvents(scenario)],
  ['POST', `${projectUrl}/planning-runs/${idPattern}/blueprint/swap-suggestions$`, () => swapSuggestions],
  ['POST', `${projectUrl}/planning-runs/${idPattern}/blueprint/discussion$`, () => blueprintDiscussion],
  ['GET', `${projectUrl}/plan-versions$`, () => ({ versions: [versionSummary] })],
  ['GET', `${projectUrl}/plan-versions/latest$`, () => planVersion],
  ['GET', `${projectUrl}/plan-versions/${idPattern}$`, () => planVersion],
  ['GET', '^/api/resource-pool/members$', () => members],
  ['GET', '^/api/resource-pool/teams$', () => teams],
  ['GET', '^/api/resource-pool/member-rules$', () => memberRules],
  ['GET', '^/api/resource-pool/skills$', () => poolSkills],
  ['GET', '^/api/resource-pool/skill-alias-groups$', () => aliasGroups],
  ['GET', '^/api/integrations/llm-endpoints$', () => settingsLlm],
  ['GET', '^/api/integrations/external-tools$', () => settingsExternalTools],
].map(([method, pattern, answer]) => ({ method, pattern: new RegExp(pattern), answer }));

/** The canned answer for a request, or null when no fixture covers it. */
export function fixtureFor(method, pathname, scenario = reviewScenario) {
  const route = routes.find((candidate) => candidate.method === method && candidate.pattern.test(pathname));
  if (!route) return null;
  const answer = route.answer(scenario);
  return answer.contentType
    ? answer
    : { status: 200, contentType: 'application/json', body: JSON.stringify(answer) };
}

/**
 * The routes the audit visits. Optional: `widths` (only these), `actions` (before the checks: click `{ role, name }`,
 * fill it when `fill` is set, press `press` on it, or hover it when `hover` is set), `fixedRun`.
 * `kind: 'blueprint'` adds C2. `run` is the planning run state of Pass A;
 * `runningStage` the stage of the run in Pass B (AUDIT_RUNNING=1). Routes the app does not have yet fail C1 and the others.
 */
export const auditRoutes = [
  { path: '/projects', kind: 'page' },
  { path: `/projects/${projectId}`, kind: 'page' },
  { path: `/projects/${projectId}/documents`, kind: 'page' },
  // Fixture routes: the fragment names the state (the app ignores it), the run state is fixed in both passes, 320 px only.
  { path: `/projects/${projectId}/documents#clarification`, kind: 'page', run: 'clarify', fixedRun: true, widths: [320] },
  { path: `/projects/${projectId}/blueprint`, kind: 'blueprint' },
  { path: `/projects/${projectId}/plan`, kind: 'page', run: 'planReady', runningStage: planStage },
  {
    path: `/projects/${projectId}/blueprint#swap-suggestions`,
    kind: 'page',
    run: 'review',
    fixedRun: true,
    widths: [320],
    actions: [
      { role: 'button', name: `Swap ${swapLayer}` },
      { role: 'button', name: 'Get suggestions' },
    ],
  },
  {
    path: `/projects/${projectId}/blueprint#blueprint-discussion`,
    kind: 'page',
    run: 'review',
    fixedRun: true,
    widths: [320],
    actions: [
      { role: 'button', name: 'Give feedback' },
      { role: 'textbox', name: 'Your message', fill: discussionMessage },
      { role: 'button', name: 'Send' },
    ],
  },
  // No discussion limits: the Give feedback button is aria-disabled with its note; the dialog cannot open.
  {
    path: `/projects/${projectId}/blueprint#blueprint-discussion-unavailable`,
    kind: 'page',
    run: 'review',
    fixedRun: true,
    widths: [320],
    withoutDiscussionLimits: true,
  },
  // Team planning scope dialogs (team-planning-scope UX spec): opened by their actions; every width, the modal is audited.
  // Start planning (Documents, no run yet) and Start new run (Blueprint, run finished) open the scope dialog; with
  // Teams picked it lists the teams.
  {
    path: `/projects/${projectId}/documents#planning-scope`,
    kind: 'page',
    run: 'none',
    fixedRun: true,
    actions: [{ role: 'button', name: 'Start planning' }],
  },
  {
    path: `/projects/${projectId}/documents#planning-scope-teams`,
    kind: 'page',
    run: 'none',
    fixedRun: true,
    actions: [
      { role: 'button', name: 'Start planning' },
      { role: 'radio', name: 'Teams' },
    ],
  },
  {
    path: `/projects/${projectId}/blueprint#planning-scope-new-run`,
    kind: 'page',
    run: 'planReady',
    fixedRun: true,
    actions: [{ role: 'button', name: 'Start new run' }],
  },
  { path: '/resource-pool', kind: 'page' },
  // Resource pool dialogs: new team, rename (through the row menu), team members, and the member form with its Team select.
  {
    path: '/resource-pool#new-team',
    kind: 'page',
    actions: [{ role: 'button', name: 'New team' }],
  },
  {
    path: '/resource-pool#rename-team',
    kind: 'page',
    actions: [
      { role: 'button', name: 'More actions for Platform team' },
      { role: 'menuitem', name: 'Rename' },
    ],
  },
  {
    path: '/resource-pool#team-members',
    kind: 'page',
    actions: [{ role: 'button', name: 'Members, Platform team' }],
  },
  {
    path: '/resource-pool#member-form',
    kind: 'page',
    actions: [{ role: 'button', name: 'Add team member' }],
  },
  // Icon button tooltips (number-field-stepper-ends plan): the tooltip is open while the checks run (C12: not clipped, not covered).
  {
    path: '/projects#duration-tooltip',
    kind: 'page',
    actions: [
      { role: 'button', name: 'Create project' },
      { role: 'button', name: 'Increase duration (weeks)', hover: true },
    ],
  },
  {
    path: '/resource-pool#member-form-tooltip',
    kind: 'page',
    actions: [
      { role: 'button', name: 'Add team member' },
      { role: 'button', name: 'Increase weekly capacity (hours)', hover: true },
    ],
  },
  {
    path: '/projects#row-action-tooltip',
    kind: 'page',
    actions: [{ role: 'button', name: lastProjectRowAction, hover: true }],
  },
  { path: '/skills', kind: 'page' },
  { path: '/settings', kind: 'page' },
];

/** The scenario a route is audited in: Pass A shows the finished state, Pass B (running) the live run. */
export function scenarioFor(route, running) {
  if (route.fixedRun) return { run: route.run, stage: blueprintStage, withoutDiscussionLimits: route.withoutDiscussionLimits === true };
  if (running) return { run: 'running', stage: route.runningStage ?? blueprintStage };
  return { run: route.run ?? 'review', stage: blueprintStage };
}

/**
 * C2 needs the 30-row Blueprint table, which the run panel replaces while the run is running.
 * So in Pass B the blueprint route is audited as a plain page; Pass A keeps C2 at full strength.
 */
export function routeKindFor(route, running) {
  return running && route.kind === 'blueprint' ? 'page' : route.kind;
}
