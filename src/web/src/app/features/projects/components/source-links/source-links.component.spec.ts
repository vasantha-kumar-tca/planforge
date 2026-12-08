import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { externalReference } from '../../testing/planning.testing';
import { SourceLinksComponent } from './source-links.component';

describe('SourceLinksComponent', () => {
  async function render(
    references: Parameters<ComponentFixture<SourceLinksComponent>['componentRef']['setInput']>[1],
  ): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SourceLinksComponent);
    fixture.componentRef.setInput('references', references);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows each reference as a link to its page', async () => {
    const root = await render([
      externalReference(),
      externalReference({
        title: 'Minimal APIs',
        url: 'https://learn.microsoft.com/aspnet/minimal',
      }),
    ]);

    const links = Array.from(root.querySelectorAll('a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      'https://learn.microsoft.com/aspnet/core/introduction-to-aspnet-core',
      'https://learn.microsoft.com/aspnet/minimal',
    ]);
    expect(links[0].textContent).toContain('Overview of ASP.NET Core');
  });

  it('opens links in a new tab without leaking the opener and says so to a screen reader', async () => {
    const root = await render([externalReference()]);

    const link = root.querySelector('a');
    expect(link?.getAttribute('target')).toBe('_blank');
    expect(link?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(link?.querySelector('.visually-hidden')?.textContent).toBe(
      ', external source: Microsoft Learn (opens in a new tab)',
    );
  });

  it('marks each page with an External badge naming its source, hidden from assistive technology', async () => {
    const root = await render([externalReference()]);

    const badge = root.querySelector('rm-external-source-badge');
    expect(badge?.textContent).toBe('External · Microsoft Learn');
    expect(badge?.getAttribute('aria-hidden')).toBe('true');
  });
});
