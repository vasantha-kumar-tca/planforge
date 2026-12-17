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

// The blueprint of a grocery ordering system: ten runtime parts (the diagram's containers) and twenty delivery and
// operations choices, so the Blueprint table keeps 30 rows. [layer, technology, skill, containerKind, origin, holders,
// responsibility]. Mirrors the server: kind Other is a tooling choice and goes in the Delivery band.
const blueprintRows = [
  ['Frontend', 'Angular', 'Angular', 'WebApp', 'Mandated', 4, 'Shop pages, basket and checkout for customers and stock screens for staff.'],
  ['Mobile app', 'Ionic with Angular', 'Angular', 'MobileApp', 'PoolAligned', 2, 'Lets customers reorder favourites and follow a delivery.'],
  ['Backend API', 'ASP.NET Core', '.NET', 'Api', 'Preferred', 5, 'Order rules, stock levels and payments.'],
  ['Notifications', 'Azure Functions', 'Azure', 'Service', 'Recommended', 0, 'Turns order events into customer emails.'],
  ['Background worker', '.NET Worker Service', '.NET', 'Service', 'PoolAligned', 3, 'Updates stock and builds invoices from order events.'],
  ['Identity', 'Microsoft Entra ID', 'Azure', 'Identity', 'Mandated', 2, 'Signs in customers and staff and issues tokens.'],
  ['Database', 'PostgreSQL', 'PostgreSQL', 'Database', 'PoolAligned', 3, 'Orders, products, stock and customers.'],
  ['Messaging', 'RabbitMQ', 'RabbitMQ', 'Queue', 'Recommended', 1, 'Carries order events to the worker and notifications.'],
  ['Cache', 'Redis', 'Redis', 'Cache', 'Preferred', 2, 'Keeps product pages and baskets close to the API.'],
  ['File storage', 'Azure Blob Storage', 'Azure', 'FileStorage', 'Recommended', 0, 'Product photos and invoice PDFs.'],
  ['Source control', 'GitHub', 'Git', 'Other', 'PoolAligned', 5, 'Holds the code and the review history.'],
  ['CI/CD', 'GitHub Actions', 'GitHub Actions', 'Other', 'Preferred', 3, 'Builds, tests and deploys every merge.'],
  ['Hosting', 'Azure App Service', 'Azure', 'Other', 'Mandated', 3, 'Runs the web app and the API.'],
  ['Container registry', 'Azure Container Registry', 'Azure', 'Other', 'Recommended', 2, 'Stores the images the worker runs from.'],
  ['Infrastructure as code', 'Bicep', 'Azure', 'Other', 'Recommended', 1, 'Describes the cloud resources in code.'],
  ['Unit testing', 'xUnit', '.NET', 'Other', 'PoolAligned', 5, 'Tests the backend rules.'],
  ['Frontend testing', 'Vitest', 'TypeScript', 'Other', 'PoolAligned', 4, 'Tests the Angular components.'],
  ['End-to-end testing', 'Playwright', 'Playwright', 'Other', 'Recommended', 1, 'Walks through ordering in a browser.'],
  ['Load testing', 'k6', 'k6', 'Other', 'Recommended', 0, 'Checks checkout under peak load.'],
  ['Observability', 'OpenTelemetry', 'OpenTelemetry', 'Other', 'Preferred', 2, 'Traces and metrics from every part.'],
  ['Logging', 'Serilog', '.NET', 'Other', 'PoolAligned', 4, 'Structured logs from the API and worker.'],
  ['Monitoring and alerts', 'Azure Monitor', 'Azure', 'Other', 'PoolAligned', 3, 'Dashboards and alerts for the team on call.'],
  ['Code quality', 'SonarCloud', 'SonarCloud', 'Other', 'Recommended', 0, 'Flags bugs and smells in every pull request.'],
  ['Dependency updates', 'Dependabot', 'GitHub', 'Other', 'Recommended', 3, 'Opens pull requests for outdated packages.'],
  ['Security scanning', 'CodeQL', 'GitHub', 'Other', 'Recommended', 1, 'Scans the code for vulnerabilities.'],
  ['Secrets management', 'Azure Key Vault', 'Azure', 'Other', 'Preferred', 2, 'Keeps connection strings and keys out of the code.'],
  ['Feature flags', 'Azure App Configuration', 'Azure', 'Other', 'Recommended', 1, 'Turns features on for a few shops first.'],
  ['API documentation', 'OpenAPI with Swagger UI', '.NET', 'Other', 'PoolAligned', 4, 'Documents the API for the mobile team.'],
  ['Build tooling', 'Nx', 'TypeScript', 'Other', 'Recommended', 0, 'Builds and caches the Angular workspace.'],
  ['Release management', 'GitHub Releases', 'GitHub', 'Other', 'Recommended', 2, 'Tags each release and keeps its notes.'],
];

/** 30 technology rows, with every origin, gap rows, and one row that replaces another choice. */
export function blueprintChoices() {
  return blueprintRows.map(([layer, technology, skillName, , origin, poolHolderCount], i) => ({
    layer,
    technology,
    skillName,
    origin,
    poolHolderCount,
    potentialGap: poolHolderCount === 0,
    rationale: `Chosen because the requirements ask for it (item ${i + 1}).`,
    evidence: [
      {
        evidenceId: `e${i + 1}`,
        quote: `The system shall support capability ${i + 1}.`,
        documentName: document.fileName,
        location: `Section ${Math.floor(i / 3) + 1}`,
      },
    ],
    replaces: layer === 'Cache' ? { technology: 'Memcached', origin: 'Recommended', mandatedSwapConfirmed: false } : null,
    references: i % 6 === 0 ? [references[0]] : [],
  }));
}

const blueprintCards = blueprintChoices();

const idOf = (layer) => `C${blueprintRows.findIndex((row) => row[0] === layer) + 1}`;
const bandOf = (kind) =>
  ['WebApp', 'MobileApp'].includes(kind) ? 'Front' : ['Database', 'FileStorage', 'Cache'].includes(kind) ? 'Data' : kind === 'Other' ? 'Delivery' : 'Services';

// Mirrors DeliveryGroupClassifier: the first rule whose keyword is in the lower-cased layer wins.
const deliveryGroupRules = [
  ['Security', ['secur', 'secret', 'vault', 'dependency update', 'scan']],
  ['Testing', ['test', 'quality']],
  ['SourceAndCiCd', ['source', 'version control', 'ci/cd', 'cicd', 'pipeline', 'infrastructure as code', 'build', 'release']],
  ['HostingAndOps', ['hosting', 'deploy', 'registry', 'monitor', 'observab', 'logging', 'feature flag', 'configuration']],
];
const deliveryGroupOf = (layer) =>
  (deliveryGroupRules.find(([, words]) => words.some((word) => layer.toLowerCase().includes(word))) ?? ['OtherTooling'])[0];

const people = [
  { id: 'P1', name: 'Customer', description: 'Orders groceries online.' },
  { id: 'P2', name: 'Store manager', description: 'Keeps stock levels up to date.' },
];
const externalSystems = [
  { id: 'X1', name: 'Payment gateway', description: 'Takes card payments.' },
  { id: 'X2', name: 'Email provider', description: 'Delivers order emails.' },
];
const arrowRows = [
  ['P1', 'Frontend', 'Places orders'],
  ['P2', 'Frontend', 'Manages stock levels'],
  ['P1', 'Mobile app', 'Reorders on the go'],
  ['Frontend', 'Identity', 'Signs users in'],
  ['Frontend', 'Backend API', 'Sends orders (JSON/HTTPS)'],
  ['Mobile app', 'Backend API', 'Calls (JSON/HTTPS)'],
  ['Backend API', 'Database', 'Reads and writes'],
  ['Backend API', 'Cache', 'Caches product pages'],
  ['Backend API', 'Messaging', 'Publishes events'],
  ['Backend API', 'X1', 'Charges cards'],
  ['Messaging', 'Notifications', 'Delivers events'],
  ['Messaging', 'Background worker', 'Delivers events'],
  ['Notifications', 'X2', 'Sends emails'],
  ['Background worker', 'File storage', 'Stores invoices'],
];
const endpointId = (name) => (/^[PX]\d$/.test(name) ? name : idOf(name));

const bandOrders = {};
const nextOrder = (band) => (bandOrders[band] = (bandOrders[band] ?? -1) + 1);

const participant = (type, name, layer = null) => ({ type, name, layer, containerKind: layer === null ? null : blueprintRows.find((row) => row[0] === layer)[3] });
const person = (name) => participant('Person', name);
const part = (layer) => participant('Container', layer, layer);
const external = (name) => participant('ExternalSystem', name);
const step = (number, from, to, label, kind) => ({ number, from, to, label, kind });
const flowEvidence = (quote, location) => [{ evidenceId: 'f1', quote, documentName: document.fileName, location }];

// Five verified user flows, as FlowViewBuilder returns them (participants by index, steps numbered by the server).
const flows = {
  madeBeforeFlows: false,
  items: [
    {
      name: 'Customer signs in',
      participants: [person('Customer'), part('Frontend'), part('Identity')],
      evidence: flowEvidence('Customers sign in with their company account through single sign-on before they order.', 'Page 2'),
      steps: [step(1, 0, 1, 'Select sign in', 'Call'), step(2, 1, 2, 'Redirect to sign-in page', 'Call'), step(3, 2, 2, 'Check credentials', 'Self'), step(4, 2, 1, 'Return ID token', 'Reply'), step(5, 1, 0, 'Show account', 'Reply')],
    },
    {
      name: 'Customer places an order',
      participants: [person('Customer'), part('Frontend'), part('Backend API'), part('Database'), part('Messaging'), external('Payment gateway')],
      evidence: flowEvidence('A customer places an order for the items in the basket and pays by card; the order is confirmed on screen.', 'Page 3'),
      steps: [step(1, 0, 1, 'Submit order', 'Call'), step(2, 1, 2, 'Send order', 'Call'), step(3, 2, 2, 'Check stock and prices', 'Self'), step(4, 2, 3, 'Save order', 'Call'), step(5, 2, 5, 'Request card payment', 'Call'), step(6, 5, 2, 'Payment authorised', 'Reply'), step(7, 2, 4, 'Publish order placed', 'Call'), step(8, 2, 1, 'Order confirmed', 'Reply'), step(9, 1, 0, 'Show confirmation', 'Reply')],
    },
    {
      name: 'Store manager updates stock',
      participants: [person('Store manager'), part('Frontend'), part('Backend API'), part('Database')],
      evidence: flowEvidence('The store manager updates stock levels for each product during the day.', 'Page 4'),
      steps: [step(1, 0, 1, 'Edit stock level', 'Call'), step(2, 1, 2, 'Send stock change', 'Call'), step(3, 2, 2, 'Validate quantity', 'Self'), step(4, 2, 3, 'Update stock', 'Call'), step(5, 2, 1, 'Stock saved', 'Reply'), step(6, 1, 0, 'Show new level', 'Reply')],
    },
    {
      name: 'Customer gets an order email',
      participants: [person('Customer'), part('Backend API'), part('Messaging'), part('Notifications'), part('Database'), external('Email provider')],
      evidence: flowEvidence('The customer receives an email that confirms the order and its delivery slot.', 'Page 3'),
      steps: [step(1, 1, 2, 'Publish order placed', 'Call'), step(2, 2, 3, 'Deliver order event', 'Call'), step(3, 3, 4, 'Read order details', 'Call'), step(4, 4, 3, 'Order details', 'Reply'), step(5, 3, 5, 'Send confirmation email', 'Call'), step(6, 5, 3, 'Accepted', 'Reply'), step(7, 5, 0, 'Deliver email', 'Call')],
    },
    {
      name: 'Customer signs out',
      participants: [person('Customer'), part('Frontend'), part('Identity')],
      evidence: flowEvidence('Customers can sign out; the site then returns to the public start page.', 'Page 2'),
      steps: [step(1, 0, 1, 'Select sign out', 'Call'), step(2, 1, 1, 'Clear client-side tokens', 'Self'), step(3, 1, 1, 'Reset signed-in state', 'Self'), step(4, 1, 2, 'End Entra ID session', 'Call'), step(5, 2, 1, 'Sign-out complete', 'Reply'), step(6, 1, 0, 'Show public page', 'Reply')],
    },
  ],
};

const blueprint = {
  runId,
  status: 'AwaitingBlueprintReview',
  approvedAt: null,
  choices: blueprintCards,
  architecture: {
    legacy: false,
    relationships: arrowRows.map(([from, to, label], i) => ({ fromId: endpointId(from), toId: endpointId(to), label, step: i + 1 })),
    nodes: [
      ...people.map((person) => ({ ...person, order: nextOrder('People'), type: 'Person', layer: null, band: 'People', containerKind: null, evidence: [] })),
      ...blueprintRows.map(([layer, , , containerKind, , , responsibility], i) => {
        const band = bandOf(containerKind);
        return {
          id: `C${i + 1}`,
          order: nextOrder(band),
          type: 'Container',
          name: layer,
          description: responsibility,
          layer,
          band,
          containerKind,
          ...(band === 'Delivery' ? { deliveryGroup: deliveryGroupOf(layer) } : {}),
          evidence: [],
        };
      }),
      ...externalSystems.map((external) => ({ ...external, order: nextOrder('External'), type: 'ExternalSystem', layer: null, band: 'External', containerKind: null, evidence: [] })),
    ],
  },
  flows,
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
export const swapLayer = 'Backend API';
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
const discussionLayers = blueprint.choices.filter((choice) => ['Backend API', 'Messaging'].includes(choice.layer));
const discussionCurrent = (layer) => discussionLayers.find((choice) => choice.layer === layer).technology;
const blueprintDiscussion = {
  answer:
    'The requirements ask for scalable processing of onboarding events, which is why these choices were proposed. ' +
    'Two alternatives are below; the Frontend choice is Mandated by your requirements, so it is left as it is.',
  proposedChanges: [
    {
      layer: 'Backend API',
      currentTechnology: discussionCurrent('Backend API'),
      technology: 'Azure Container Apps with a managed ingress and revision based rollouts',
      skillName: 'Azure',
      reason: 'Runs containers without managing a cluster, and three people in the pool already hold the skill.',
      poolHolderCount: 3,
      originIfAccepted: 'PoolAligned',
      potentialGap: false,
    },
    {
      layer: 'Messaging',
      currentTechnology: discussionCurrent('Messaging'),
      technology: 'Apache Pulsar with geo-replication across the regional offices',
      skillName: 'Pulsar',
      reason: 'Fits the multi-region onboarding events, but nobody in the pool holds it yet.',
      poolHolderCount: 0,
      originIfAccepted: 'Recommended',
      potentialGap: true,
    },
  ],
  mandatedLayersLeftOut: ['Frontend'],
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
