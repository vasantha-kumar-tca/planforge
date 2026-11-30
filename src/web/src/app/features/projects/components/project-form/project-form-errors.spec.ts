import {
  buildSummaryItems,
  checkFormShape,
  DURATION_KEY,
  durationFieldIdOf,
  NAME_KEY,
  nameFieldIdOf,
} from './project-form-errors';

describe('checkFormShape', () => {
  it('builds a draft from a whole number', () => {
    expect(checkFormShape('Payments', ' 12 ')).toEqual({
      valid: true,
      draft: { name: 'Payments', durationWeeks: 12 },
    });
  });

  it('leaves an empty duration for the API to report as missing', () => {
    expect(checkFormShape('Payments', '  ')).toEqual({
      valid: true,
      draft: { name: 'Payments', durationWeeks: null },
    });
  });

  it.each(['abc', '1.5', '-3', '1e3'])('rejects %s as not a whole number', (text) => {
    const result = checkFormShape('Payments', text);

    expect(result).toEqual({
      valid: false,
      errors: {
        [DURATION_KEY]: ['Enter the duration as a whole number of weeks, for example 12.'],
      },
    });
  });

  it('passes the name through untouched, since the API owns name rules', () => {
    expect(checkFormShape('', '5')).toEqual({
      valid: true,
      draft: { name: '', durationWeeks: 5 },
    });
  });
});

describe('buildSummaryItems', () => {
  it('links field messages to their field', () => {
    const items = buildSummaryItems(
      { [NAME_KEY]: ['Too long.'], [DURATION_KEY]: ['Too short.'] },
      null,
      'form',
    );

    expect(items).toEqual([
      { message: 'Too long.', targetId: nameFieldIdOf('form') },
      { message: 'Too short.', targetId: durationFieldIdOf('form') },
    ]);
  });

  it('makes one item per message', () => {
    expect(buildSummaryItems({ [NAME_KEY]: ['One.', 'Two.'] }, null, 'form')).toHaveLength(2);
  });

  it('adds the form message last, linked to nothing', () => {
    const items = buildSummaryItems({ [NAME_KEY]: ['Bad.'] }, 'Try later.', 'form');

    expect(items.at(-1)).toEqual({ message: 'Try later.', targetId: null });
  });

  it('keeps an unknown key as a message without a target', () => {
    expect(buildSummaryItems({ other: ['Odd.'] }, null, 'form')).toEqual([
      { message: 'Odd.', targetId: null },
    ]);
  });
});
