import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ProcessingStatus } from './processing-status';

describe('ProcessingStatus', () => {
  let fixture: ComponentFixture<ProcessingStatus>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  async function render(inputs: Record<string, unknown>): Promise<void> {
    fixture = TestBed.createComponent(ProcessingStatus);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
  }

  it('shows the label as text with a decorative spinner while running', async () => {
    await render({ kind: 'running', label: 'Checking' });

    expect(root().querySelector('.label')?.textContent).toBe('Checking');
    expect(root().querySelector('.spinner')?.getAttribute('aria-hidden')).toBe('true');
    expect(root().querySelector('progress')).toBeNull();
  });

  it('shows a named bar and the percentage when one is given', async () => {
    await render({
      kind: 'running',
      label: 'Extracting',
      percentage: 40,
      progressLabel: 'Extraction progress for plan.md',
    });

    expect(root().querySelector('progress')?.getAttribute('aria-label')).toBe(
      'Extraction progress for plan.md',
    );
    expect(root().querySelector('.percentage')?.textContent).toBe('40 %');
  });

  it('puts the bar on a second line under the label', async () => {
    await render({ kind: 'running', label: 'Uploading', percentage: 5, progressLabel: 'x' });

    expect(root().querySelector('.line progress')).toBeNull();
    expect(root().querySelector('.progress progress')).not.toBeNull();
  });

  it('shows the bar at 0 %', async () => {
    await render({ kind: 'running', label: 'Uploading', percentage: 0, progressLabel: 'x' });

    expect(root().querySelector('.percentage')?.textContent).toBe('0 %');
  });

  it('shows an icon, not a spinner, for the other kinds', async () => {
    await render({ kind: 'done', label: 'Ready · 12 chunks' });

    expect(root().querySelector('svg')).not.toBeNull();
    expect(root().querySelector('.spinner')).toBeNull();
  });

  it('shows the detail below the line', async () => {
    await render({ kind: 'failed', label: 'Failed', detail: 'The file is empty.' });

    expect(root().querySelector('.detail')?.textContent).toBe('The file is empty.');
  });
});
