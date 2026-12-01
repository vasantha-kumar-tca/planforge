// Deterministic API answers for the layout audit (ADR 0036). Shapes mirror the DTO interfaces in
// src/web/src/app/features/**/models; update them in the same change as a model.
// Pure data, no I/O: `fixtureFor` maps a request to { status, body } or null.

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

const run = {
  runId,
  projectId,
  status: 'AwaitingBlueprintReview',
  stage: 'DesigningBlueprint',
  chunksAnalysed: 42,
  chunkTotal: 42,
  failure: null,
  canRetry: false,
  createdAt: timestamp,
  updatedAt: timestamp,
};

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
    };
  });
}

const blueprint = {
  runId,
  status: 'AwaitingBlueprintReview',
  approvedAt: null,
  choices: blueprintChoices(),
};

const memberSkills = [
  ['.NET', 5],
  ['Angular', 4],
  ['PostgreSQL', 3],
  ['Azure', 3],
  ['TypeScript', 4],
];

const members = Array.from({ length: 8 }, (_, i) => ({
  id: `44444444-4444-4444-8444-44444444444${i}`,
  name: `Team member ${i + 1}`,
  weeklyCapacityHours: 32 + (i % 3) * 4,
  skills: memberSkills.slice(0, 2 + (i % 4)).map(([name, proficiency]) => ({ name, proficiency })),
}));

const memberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 1,
  minimumProficiency: 1,
  maximumProficiency: 5,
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

const sse = (event) => ({ status: 200, contentType: 'text/event-stream', body: `event: progress\ndata: ${JSON.stringify(event)}\n\n` });

const idPattern = '[0-9a-f-]{36}';
const routes = [
  ['GET', '^/api/projects$', () => [projectSummary]],
  ['GET', '^/api/projects/rules$', () => projectRules],
  ['GET', `^/api/projects/${idPattern}$`, () => projectDetail],
  ['GET', `^/api/projects/${idPattern}/documents/${idPattern}$`, () => document],
  [
    'GET',
    `^/api/projects/${idPattern}/documents/${idPattern}/events$`,
    () =>
      sse({ documentId, status: 'Ready', percent: null, chunkCount: document.chunkCount, failure: null }),
  ],
  ['GET', `^/api/projects/${idPattern}/planning-runs/latest$`, () => run],
  ['GET', `^/api/projects/${idPattern}/planning-runs/${idPattern}$`, () => run],
  ['GET', `^/api/projects/${idPattern}/planning-runs/${idPattern}/blueprint$`, () => blueprint],
  ['GET', `^/api/projects/${idPattern}/planning-runs/${idPattern}/events$`, () => sse(run)],
  ['GET', '^/api/resource-pool/members$', () => members],
  ['GET', '^/api/resource-pool/member-rules$', () => memberRules],
  ['GET', '^/api/resource-pool/skills$', () => poolSkills],
  ['GET', '^/api/resource-pool/skill-alias-groups$', () => aliasGroups],
].map(([method, pattern, answer]) => ({ method, pattern: new RegExp(pattern), answer }));

/** The canned answer for a request, or null when no fixture covers it. */
export function fixtureFor(method, pathname) {
  const route = routes.find((candidate) => candidate.method === method && candidate.pattern.test(pathname));
  if (!route) return null;
  const answer = route.answer();
  return answer.contentType
    ? answer
    : { status: 200, contentType: 'application/json', body: JSON.stringify(answer) };
}

/** The routes the audit visits. `kind: 'blueprint'` adds C2. Routes the app does not have yet fail C1 and the others. */
export const auditRoutes = [
  { path: '/projects', kind: 'page' },
  { path: `/projects/${projectId}`, kind: 'page' },
  { path: `/projects/${projectId}/documents`, kind: 'page' },
  { path: `/projects/${projectId}/blueprint`, kind: 'blueprint' },
  { path: `/projects/${projectId}/plan`, kind: 'page' },
  { path: '/resource-pool', kind: 'page' },
  { path: '/skills', kind: 'page' },
];
