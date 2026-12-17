import { TestBed } from '@angular/core/testing';
import { type ExternalReference, type ExternalToolUsage } from '../../models/planning.model';
import { externalReference, externalToolUsage, techChoice } from '../../testing/planning.testing';
import { ExternalToolsSummaryComponent } from './external-tools-summary.component';

describe('ExternalToolsSummaryComponent', () => {
  async function render(
    usage: ExternalToolUsage | null,
    citedPages: readonly ExternalReference[] = [],
  ): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(ExternalToolsSummaryComponent);
    fixture.componentRef.setInput('usage', usage);
    fixture.componentRef.setInput('citedPages', citedPages);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('draws nothing when no usage was recorded', async () => {
    const element = await render(null);

    expect(element.querySelector('section')).toBeNull();
  });

  it('counts calls, refusals and failures per source under a References heading', async () => {
    const element = await render(externalToolUsage());

    expect(element.querySelector('h3 .title')?.textContent).toBe('References');
    expect(element.querySelector('.source')?.textContent.replaceAll(/\s+/g, ' ').trim()).toBe(
      'Solution Architect · Microsoft Learn: 3 calls, 1 refused, 0 failed',
    );
  });

  it('says "source unavailable" with a warning icon when the server could not be reached', async () => {
    const usage = externalToolUsage({
      sources: [
        {
          sourceName: 'MicrosoftLearn',
          sourceDisplayName: 'Microsoft Learn',
          calls: 0,
          refused: 0,
          failed: 0,
          unavailable: true,
        },
      ],
    });

    const element = await render(usage);

    expect(element.querySelector('.source')?.textContent.replaceAll(/\s+/g, ' ')).toContain(
      'Solution Architect · Microsoft Learn: source unavailable',
    );
    expect(element.querySelector('.source rm-icon')).not.toBeNull();
  });

  it('lists the cited pages with their count', async () => {
    const element = await render(externalToolUsage(), [
      externalReference(),
      externalReference({
        title: 'Minimal APIs',
        url: 'https://learn.microsoft.com/aspnet/minimal',
      }),
    ]);

    expect(element.querySelector('.cited')?.textContent.trim()).toBe('Pages cited: 2');
    expect(element.querySelectorAll('rm-source-links a')).toHaveLength(2);
  });

  it('says so when no page was cited', async () => {
    const element = await render(externalToolUsage());

    expect(element.querySelector('.cited')?.textContent).toBe('No pages cited.');
    expect(element.querySelector('rm-source-links')).toBeNull();
  });

  it('says across how many choices the pages were cited when coverage is given', async () => {
    const fixture = TestBed.createComponent(ExternalToolsSummaryComponent);
    fixture.componentRef.setInput('usage', externalToolUsage());
    fixture.componentRef.setInput('citedPages', [externalReference(), externalReference()]);
    fixture.componentRef.setInput('choices', [
      techChoice({ layer: 'A', references: [externalReference()] }),
      techChoice({ layer: 'B', references: [externalReference()] }),
      techChoice({ layer: 'C', references: [] }),
    ]);
    await fixture.whenStable();

    const cited = (fixture.nativeElement as HTMLElement).querySelector('.cited');
    expect(cited?.textContent.replaceAll(/\s+/g, ' ').trim()).toBe(
      'Pages cited: 2 across 2 of 3 choices',
    );
  });

  it('is collapsed by default and opens to show the source lines and links', async () => {
    const fixture = TestBed.createComponent(ExternalToolsSummaryComponent);
    fixture.componentRef.setInput('usage', externalToolUsage());
    fixture.componentRef.setInput('citedPages', [externalReference()]);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = element.querySelector<HTMLButtonElement>('h3 button');
    const body = element.querySelector<HTMLElement>('.body');

    expect(button?.getAttribute('aria-expanded')).toBe('false');
    expect(body?.hidden).toBe(true);
    expect(button?.getAttribute('aria-controls')).toBe(body?.id);

    button?.click();
    await fixture.whenStable();

    expect(button?.getAttribute('aria-expanded')).toBe('true');
    expect(body?.hidden).toBe(false);
    expect(element.querySelectorAll('rm-source-links a')).toHaveLength(1);
  });

  it('summarises the cited pages while collapsed', async () => {
    const element = await render(externalToolUsage(), [
      externalReference(),
      externalReference({ title: 'Other', url: 'https://learn.microsoft.com/other' }),
    ]);

    expect(element.querySelector('h3 .title')?.textContent).toBe('References');
    expect(element.querySelector('.hint')?.textContent.trim()).toBe('· 2 pages cited');
  });

  it('summarises "no pages cited" while collapsed', async () => {
    const element = await render(externalToolUsage());

    expect(element.querySelector('.hint')?.textContent.trim()).toBe('· no pages cited');
  });

  it('keeps an unavailable source visible in the collapsed summary', async () => {
    const usage = externalToolUsage({
      sources: [
        {
          sourceName: 'MicrosoftLearn',
          sourceDisplayName: 'Microsoft Learn',
          calls: 0,
          refused: 0,
          failed: 0,
          unavailable: true,
        },
      ],
    });

    const element = await render(usage, [externalReference()]);

    expect(element.querySelector('.hint')?.textContent.trim()).toBe(
      '· 1 page cited · source unavailable',
    );
  });

  it('shows only the page count without coverage', async () => {
    const element = await render(externalToolUsage(), [externalReference()]);

    expect(element.querySelector('.cited')?.textContent.trim()).toBe('Pages cited: 1');
  });
});
