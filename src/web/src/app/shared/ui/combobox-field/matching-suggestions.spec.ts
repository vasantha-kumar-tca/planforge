import { matchingSuggestions } from './matching-suggestions';

const skills = ['React Native', 'Angular', 'React', 'Preact', '.NET'];

describe('matchingSuggestions', () => {
  it('returns every suggestion for empty or blank text', () => {
    expect(matchingSuggestions(skills, '')).toEqual(skills);
    expect(matchingSuggestions(skills, '   ')).toEqual(skills);
  });

  it('lists names that start with the text before names that contain it, each in input order', () => {
    expect(matchingSuggestions(skills, 're')).toEqual(['React Native', 'React', 'Preact']);
  });

  it('ignores case', () => {
    expect(matchingSuggestions(skills, 'ANG')).toEqual(['Angular']);
  });

  it('returns nothing when no suggestion matches', () => {
    expect(matchingSuggestions(skills, 'cobol')).toEqual([]);
  });

  it('treats characters of the text literally', () => {
    expect(matchingSuggestions(skills, '.net')).toEqual(['.NET']);
  });
});
