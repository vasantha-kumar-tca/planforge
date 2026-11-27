// Pure-logic tests for the board model: tickets, reports, attention and the delivery grace period.
// Run with `npm test` (node:test, no extra packages).
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { ReportGraceMs, deriveModel } from '../public/model.js';
import { nearestSkin, skins } from '../public/persona-generator.js';

const Lead = 'scrum-master';
const Reviewer = 'code-reviewer';
const roster = { mainAgent: Lead, members: [], seats: {} };

let counter = 0;
const event = (kind, ts, data = {}) => ({ id: `e${(counter += 1)}`, ts, run: 'main', agent: Lead, kind, ...data });

/** A background delegation to the reviewer: delegate, launch receipt, then the subagent run starts. */
function backgroundReview(startTs = 1000) {
  return [
    event('delegate', startTs, { toolUseId: 'tu1', assignee: Reviewer, title: 'Review the change', brief: 'Please review.' }),
    event('result', startTs + 10, { toolUseId: 'tu1', text: 'Async agent launched successfully.' }),
    event('run-start', startTs + 20, { run: 'agent-r1', agent: Reviewer, toolUseId: 'tu1', title: 'Review the change' }),
  ];
}

const runEnd = (ts) => event('run-end', ts, { run: 'agent-r1', agent: Reviewer, toolUseId: 'tu1' });
const handBack = (ts, text) => event('report', ts, { fromRun: 'agent-r1', text });
const build = (events, cutoff = null) => deriveModel(events, { roster, cutoff, repoRoot: '' });
const reportMessages = (model) => model.chat.filter((m) => m.kind === 'report');

describe('delegation and reports', () => {
  it('ignores the launch receipt of a background run', () => {
    const model = build(backgroundReview(), 5000);
    const [ticket] = model.tickets;

    assert.equal(ticket.report, null);
    assert.equal(ticket.status, 'review');
    assert.equal(reportMessages(model).length, 0);
  });

  it('attaches the hand-back report to its ticket through fromRun', () => {
    const model = build([...backgroundReview(), runEnd(3000), handBack(3050, 'All good.')], 9000);
    const [ticket] = model.tickets;

    assert.equal(model.tickets.length, 1);
    assert.equal(ticket.report, 'All good.');
    assert.equal(ticket.status, 'done');
  });

  it('shows a background report in the team chat, addressed to the lead', () => {
    const model = build([...backgroundReview(), runEnd(3000), handBack(3050, 'All good.')], 9000);
    const [message] = reportMessages(model);

    assert.equal(message.from, Reviewer);
    assert.equal(message.to, Lead);
    assert.equal(message.text, 'All good.');
    assert.equal(message.ticket.key, model.tickets[0].key);
  });

  it('shows one report per ticket when a foreground result and a hand-back both arrive', () => {
    const events = [
      event('delegate', 1000, { toolUseId: 'tu1', assignee: Reviewer, title: 'Review', brief: '' }),
      event('run-start', 1020, { run: 'agent-r1', agent: Reviewer, toolUseId: 'tu1', title: 'Review' }),
      event('result', 2000, { toolUseId: 'tu1', text: 'Foreground answer.' }),
      handBack(2050, 'Hand-back answer.'),
    ];

    const model = build(events, 9000);
    const messages = reportMessages(model);

    assert.equal(messages.length, 1);
    assert.equal(messages[0].text, 'Foreground answer.');
    assert.equal(model.tickets[0].report, 'Foreground answer.');
  });
});

describe('attention', () => {
  const statusOf = (text) => build([...backgroundReview(), runEnd(3000), handBack(3050, text)], 9000).tickets[0].status;

  it('flags the reviewer verdict line, with or without markdown markers', () => {
    assert.equal(statusOf('Verdict: CHANGES REQUIRED\n\n1. Fix the test.'), 'attention');
    assert.equal(statusOf('Summary.\n\n**Verdict: CHANGES REQUIRED**'), 'attention');
    assert.equal(statusOf('## Verdict: CHANGES REQUIRED'), 'attention');
    assert.equal(statusOf('**Verdict:** CHANGES REQUIRED'), 'attention');
  });

  it('treats an APPROVE verdict as done, even when it mentions an earlier CHANGES REQUIRED', () => {
    assert.equal(statusOf('Verdict: APPROVE\n\nThe earlier CHANGES REQUIRED items are fixed.'), 'done');
  });

  it('does not treat the word blocked or other prose as attention', () => {
    assert.equal(statusOf('The migration was blocked earlier but is fine now. It cannot proceed without it, so it is done.'), 'done');
    assert.equal(statusOf('Tests are failing on purpose in the demo; stop and report was not needed.'), 'done');
  });

  it('is case sensitive', () => {
    assert.equal(statusOf('verdict: changes required'), 'done');
  });
});

describe('report grace period', () => {
  const endedWithoutReport = [...backgroundReview(), runEnd(3000)];

  it('keeps a report-less ended ticket in progress until the grace period passes', () => {
    const model = build(endedWithoutReport, 3000 + ReportGraceMs - 1);

    assert.equal(model.tickets[0].status, 'review');
  });

  it('treats it as delivered once the grace period has passed', () => {
    const model = build(endedWithoutReport, 3000 + ReportGraceMs);

    assert.equal(model.tickets[0].status, 'done');
  });

  it('decides attention versus done from a report that arrives inside the grace period', () => {
    const closing = event('say', 2900, { run: 'agent-r1', agent: Reviewer, text: 'Looking fine.' });
    const events = [...backgroundReview(), closing, runEnd(3000), handBack(3050, 'Verdict: CHANGES REQUIRED')];

    assert.equal(build(events, 3100).tickets[0].status, 'attention');
  });

  it('does not use a closing remark as the verdict while the real report is still due', () => {
    const closing = event('say', 2900, { run: 'agent-r1', agent: Reviewer, text: 'Verdict: CHANGES REQUIRED' });
    const model = build([...backgroundReview(), closing, runEnd(3000)], 3100);

    assert.equal(model.tickets[0].status, 'review');
  });
});

describe('status bubbles', () => {
  it('shows the friendly tool label, never the raw input', () => {
    const tool = event('tool', 5000, {
      name: 'Bash', summary: 'cat C:/Users/someone/secret/file.txt', label: 'Reading the file',
    });
    const model = build([tool], 5100);

    assert.equal(model.agents[Lead].bubble.text, 'Reading the file');
  });
});

describe('nearestSkin', () => {
  it('keeps palette tones and maps other colours into the palette', () => {
    assert.equal(nearestSkin('#f1c27d'), '#f1c27d');
    assert.ok(skins.includes(nearestSkin('#ffffff')));
  });

  it('accepts #rgb shorthand', () => {
    assert.equal(nearestSkin('#fc8'), nearestSkin('#ffcc88'));
  });

  it('falls back to the default tone for values that are not hex colours', () => {
    assert.equal(nearestSkin('tan'), skins[0]);
    assert.equal(nearestSkin('#12345'), skins[0]);
    assert.equal(nearestSkin(undefined), skins[0]);
  });
});
