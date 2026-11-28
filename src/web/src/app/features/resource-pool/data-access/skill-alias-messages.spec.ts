import { type SkillAliasGroup } from '../models/skill-alias.model';
import { joinWithAnd, suggestionsMessage } from './skill-alias-messages';

const created: SkillAliasGroup = {
  id: 'g-1',
  canonicalName: '.NET',
  aliases: ['C#'],
  status: 'Suggested',
};

describe('suggestionsMessage', () => {
  it.each([
    [1, 'The assistant suggested 1 alias group. Review it under Alias suggestions to review.'],
    [2, 'The assistant suggested 2 alias groups. Review them under Alias suggestions to review.'],
  ])('names %i created group(s)', (count, text) => {
    const response = {
      createdGroups: Array.from({ length: count }, () => created),
      consideredSkillCount: 5,
      discardedGroupCount: 0,
    };

    expect(suggestionsMessage(response)).toBe(text);
  });

  it.each([
    [
      0,
      'No new suggestions. Every skill is already in a confirmed group or waiting for your review.',
    ],
    [1, 'No new suggestions for the 1 skill not yet in a group.'],
    [7, 'No new suggestions for the 7 skills not yet in a group.'],
  ])('explains zero suggestions when %i skills were considered', (considered, text) => {
    expect(
      suggestionsMessage({
        createdGroups: [],
        consideredSkillCount: considered,
        discardedGroupCount: 0,
      }),
    ).toBe(text);
  });

  it.each([
    [1, ' 1 suggestion was left out because it repeated or overlapped an existing group.'],
    [3, ' 3 suggestions were left out because they repeated or overlapped existing groups.'],
  ])('adds one general sentence for %i discarded group(s)', (discarded, suffix) => {
    const message = suggestionsMessage({
      createdGroups: [created],
      consideredSkillCount: 4,
      discardedGroupCount: discarded,
    });

    expect(message.endsWith(suffix)).toBe(true);
  });
});

describe('joinWithAnd', () => {
  it.each([
    [[], ''],
    [['C#'], 'C#'],
    [['C#', 'ASP.NET Core'], 'C# and ASP.NET Core'],
    [['A', 'B', 'C'], 'A, B and C'],
  ])('joins %j as "%s"', (names, text) => {
    expect(joinWithAnd(names)).toBe(text);
  });
});
