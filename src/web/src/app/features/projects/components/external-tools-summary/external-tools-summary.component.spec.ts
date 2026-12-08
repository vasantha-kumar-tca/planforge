import { TestBed } from '@angular/core/testing';
import { type ExternalReference, type ExternalToolUsage } from '../../models/planning.model';
import { externalReference, externalToolUsage } from '../../testing/planning.testing';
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

  it('counts calls, refusals and failures per source under an External sources heading', async () => {
    const element = await render(externalToolUsage());

    expect(element.querySelector('h3')?.textContent).toBe('External sources');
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

    expect(element.querySelector('.cited')?.textContent).toBe('Pages cited: 2');
    expect(element.querySelectorAll('rm-source-links a')).toHaveLength(2);
  });

  it('says so when no page was cited', async () => {
    const element = await render(externalToolUsage());

    expect(element.querySelector('.cited')?.textContent).toBe('No pages cited.');
    expect(element.querySelector('rm-source-links')).toBeNull();
  });
});
