import { agentText } from '../testing/planning.testing';
import { applyAgentText, MAX_DRAFT_LINES, parseAgentText } from './agent-text';

describe('parseAgentText', () => {
  it('reads a well-formed payload', () => {
    expect(parseAgentText(JSON.stringify(agentText()))).toEqual(agentText());
  });

  it.each(['not json', '{}', '{"stage":"x","line":"1","text":"a"}', 'null', '[]'])(
    'ignores %s',
    (data) => {
      expect(parseAgentText(data)).toBeNull();
    },
  );
});

describe('applyAgentText', () => {
  it('puts the first server line first, without an empty gap', () => {
    expect(applyAgentText(null, agentText({ line: 1, text: 'B' }))).toEqual({
      stage: 'DecomposingTasks',
      attempt: 1,
      lines: ['B'],
    });
  });

  it('keeps a gap when the first update is a later line', () => {
    expect(applyAgentText(null, agentText({ line: 3, text: 'C' })).lines).toEqual(['', '', 'C']);
  });

  it('replaces a line by its number and never appends', () => {
    let draft = applyAgentText(null, agentText({ line: 1, text: 'Set' }));
    draft = applyAgentText(draft, agentText({ line: 1, text: 'Set up CI' }));
    draft = applyAgentText(draft, agentText({ line: 1, text: 'Set up CI' }));

    expect(draft.lines).toEqual(['Set up CI']);
  });

  it('starts again on a higher attempt', () => {
    let draft = applyAgentText(null, agentText({ line: 2, text: 'old' }));
    draft = applyAgentText(draft, agentText({ attempt: 2, line: 1, text: 'new' }));

    expect(draft).toEqual({ stage: 'DecomposingTasks', attempt: 2, lines: ['new'] });
  });

  it('drops an update from an older attempt', () => {
    const draft = applyAgentText(null, agentText({ attempt: 2, text: 'new' }));

    expect(applyAgentText(draft, agentText({ attempt: 1, text: 'old' }))).toBe(draft);
  });

  it('starts again for another stage', () => {
    const draft = applyAgentText(null, agentText({ line: 3 }));

    expect(
      applyAgentText(draft, agentText({ stage: 'AllocatingCapacity', text: 'x' })).lines,
    ).toEqual(['x']);
  });

  it.each([0, -1, 1.5, MAX_DRAFT_LINES + 1])('ignores line %s', (line) => {
    const draft = applyAgentText(null, agentText({ text: 'A' }));

    expect(applyAgentText(draft, agentText({ line, text: 'B' })).lines).toEqual(['A']);
  });
});
