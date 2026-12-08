import { externalCall } from '../../testing/planning.testing';
import { externalCallIcon, externalCallText } from './external-call-line';

describe('externalCallText', () => {
  it.each([
    [
      { status: 'Running' as const },
      'Solution Architect is searching Microsoft Learn: "Azure Service Bus"',
    ],
    [
      { status: 'Done' as const },
      'Solution Architect searched Microsoft Learn: "Azure Service Bus"',
    ],
    [
      {
        status: 'Running' as const,
        toolKind: 'Fetch' as const,
        target: 'learn.microsoft.com/azure',
      },
      'Solution Architect is fetching from Microsoft Learn: learn.microsoft.com/azure',
    ],
    [
      { status: 'Done' as const, toolKind: 'Fetch' as const, target: 'learn.microsoft.com/azure' },
      'Solution Architect read a page on Microsoft Learn: learn.microsoft.com/azure',
    ],
    [
      { status: 'Done' as const, toolKind: 'Other' as const },
      'Solution Architect called Microsoft Learn (microsoft_docs_search)',
    ],
    [{ status: 'Failed' as const }, 'Failed: Solution Architect could not reach Microsoft Learn'],
    [
      { status: 'TimedOut' as const },
      'Timed out: Microsoft Learn did not answer Solution Architect in time',
    ],
  ])('words %o', (overrides, expected) => {
    expect(externalCallText(externalCall(overrides))).toBe(expected);
  });

  it.each([
    ['UrlNotAllowed', 'host not allowed'],
    ['BudgetUsedUp', 'call limit for this step reached'],
    ['ArgumentTooLong', 'request too long'],
    ['HiddenCharacter', 'request contained hidden characters'],
    ['UnsupportedArgument', 'request could not be checked'],
  ] as const)('says why a %s call was refused', (refusal, reason) => {
    const call = externalCall({ status: 'Refused', refusal, target: null });

    expect(externalCallText(call)).toBe(`Refused: Solution Architect, Microsoft Learn: ${reason}`);
  });

  it('adds the target to a refused call when there is one', () => {
    const call = externalCall({
      status: 'Refused',
      refusal: 'UrlNotAllowed',
      target: 'example.com',
    });

    expect(externalCallText(call)).toContain('(example.com)');
  });
});

describe('externalCallIcon', () => {
  it.each([
    ['Running', 'more'],
    ['Done', 'check'],
    ['Refused', 'ban'],
    ['Failed', 'warning'],
    ['TimedOut', 'clock'],
  ] as const)('shows %s with %s', (status, icon) => {
    expect(externalCallIcon(externalCall({ status }))).toBe(icon);
  });
});
