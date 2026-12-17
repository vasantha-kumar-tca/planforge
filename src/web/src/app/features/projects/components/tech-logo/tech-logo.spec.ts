import { GENERIC_ICONS } from './diagram-icons';
import { findTechLogo, logoFor, markFillOnTile, normaliseTechnology } from './tech-logo';
import { TECH_LOGOS } from './tech-logos';

describe('findTechLogo', () => {
  it('matches an exact name', () => {
    expect(findTechLogo('Angular')?.key).toBe('angular');
  });

  it('matches an alias and ignores case and punctuation', () => {
    expect(findTechLogo('ASP.NET Core')?.key).toBe('dotnet');
    expect(findTechLogo('Microsoft Entra ID')?.key).toBe('entra');
    expect(findTechLogo('Postgres')?.key).toBe('postgresql');
  });

  it('takes the leftmost whole-word match', () => {
    expect(findTechLogo('Ionic with Angular')?.key).toBe('ionic');
    expect(findTechLogo('.NET Worker Service')?.key).toBe('dotnet');
    expect(findTechLogo('GitHub Releases')?.key).toBe('github');
  });

  it('takes the longest run at that position', () => {
    expect(findTechLogo('GitHub Actions')?.key).toBe('githubactions');
  });

  it('does not match inside a word', () => {
    expect(findTechLogo('Nxt')).toBeNull();
    expect(findTechLogo('Reduxer')).toBeNull();
  });

  it('finds nothing for an unknown technology', () => {
    expect(findTechLogo('Bicep')).toBeNull();
    expect(findTechLogo('')).toBeNull();
  });
});

describe('normaliseTechnology', () => {
  it('lower-cases, drops punctuation and collapses spaces', () => {
    expect(normaliseTechnology('  OpenAPI,  with (Swagger UI) ')).toBe('openapi with swagger ui');
    expect(normaliseTechnology('C# / .NET')).toBe('c# .net');
  });
});

describe('logoFor', () => {
  it('returns a brand mark with its brand colour', () => {
    const logo = logoFor('Angular', 'WebApp');
    expect(logo.isGeneric).toBe(false);
    expect(logo.viewBox).toBe('0 0 24 24');
    expect(logo.fill).toBe('#0F0F11');
  });

  it('returns Azure art without a fill', () => {
    const logo = logoFor('Azure Functions', 'Service');
    expect(logo.isGeneric).toBe(false);
    expect(logo.viewBox).toBe('0 0 18 18');
    expect(logo.fill).toBeNull();
  });

  it('falls back to the icon of the container kind', () => {
    const logo = logoFor('Bicep', 'Database');
    expect(logo.isGeneric).toBe(true);
    expect(logo.svg).toBe(GENERIC_ICONS['Database']);
  });

  it('falls back to the icon of the delivery group', () => {
    expect(logoFor('CodeQL', 'Security').svg).toBe(GENERIC_ICONS['Security']);
  });

  it('shows a plain box for an unknown fallback', () => {
    expect(logoFor('Bicep', 'Nonsense').svg).toBe(GENERIC_ICONS['Box']);
    expect(logoFor('Bicep', null).svg).toBe(GENERIC_ICONS['Box']);
  });

  it('does not take an inherited property name as an icon', () => {
    expect(logoFor('Bicep', 'constructor').svg).toBe(GENERIC_ICONS['Box']);
  });
});

describe('markFillOnTile', () => {
  it('keeps a brand colour that is clear on the tile', () => {
    expect(markFillOnTile('3880FF')).toBe('#3880FF');
  });

  it('uses the text colour for a mark that would fade into the tile', () => {
    expect(markFillOnTile('00FF74')).toBe('#1a1530');
  });
});

describe('the logo table', () => {
  it('names a source, a version and a licence for every logo', () => {
    for (const logo of TECH_LOGOS) {
      expect(logo.source, logo.key).toMatch(/^(simple-icons|azure)$/);
      expect(logo.version, logo.key).not.toBe('');
      expect(logo.licence, logo.key).not.toBe('');
    }
  });

  it('has unique keys and aliases', () => {
    const aliases = TECH_LOGOS.flatMap((logo) => logo.aliases);
    expect(new Set(aliases).size).toBe(aliases.length);
    expect(new Set(TECH_LOGOS.map((logo) => logo.key)).size).toBe(TECH_LOGOS.length);
  });

  it('keeps every alias in normal form', () => {
    for (const alias of TECH_LOGOS.flatMap((logo) => logo.aliases)) {
      expect(normaliseTechnology(alias)).toBe(alias);
    }
  });

  it('draws no script, event handler or external reference', () => {
    for (const logo of TECH_LOGOS) {
      expect(logo.svg, logo.key).not.toMatch(/<script|\son[a-z]+=|href=|<image|<use/i);
    }
  });
});
