import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { OLDER_VERSION_ID, versionList } from '../../testing/plan-version.testing';
import { VERSION_ID } from '../../testing/plan-hierarchy.testing';
import { type CompareChoice, PlanVersionsDialogComponent } from './plan-versions-dialog.component';

describe('PlanVersionsDialogComponent', () => {
  let fixture: ComponentFixture<PlanVersionsDialogComponent>;
  let root: HTMLElement;
  let compared: CompareChoice[];
  let viewed: string[];
  let restored: string[];
  let retries: number;

  async function render(inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(PlanVersionsDialogComponent);
    fixture.componentRef.setInput('versions', versionList().versions);
    fixture.componentRef.setInput('open', true);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    compared = [];
    viewed = [];
    restored = [];
    retries = 0;
    fixture.componentInstance.compareRequested.subscribe((choice) => compared.push(choice));
    fixture.componentInstance.viewRequested.subscribe((id) => viewed.push(id));
    fixture.componentInstance.restoreRequested.subscribe((id) => restored.push(id));
    fixture.componentInstance.retryRequested.subscribe(() => retries++);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function byLabel(label: string): HTMLButtonElement {
    const found = root.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`);
    if (found === null) {
      throw new Error(`No button labelled ${label}`);
    }
    return found;
  }

  function byText(text: string): HTMLButtonElement | undefined {
    return Array.from(root.querySelectorAll<HTMLButtonElement>('button')).find(
      (candidate) => candidate.textContent.trim() === text,
    );
  }

  it('lists the versions newest first with Current and Viewing tags', async () => {
    await render({ viewingVersionId: OLDER_VERSION_ID });

    const rows = Array.from(root.querySelectorAll('tbody tr'));
    expect(rows.map((row) => row.querySelector('th')?.textContent.trim())).toEqual(['3', '2', '1']);
    expect(rows[0]?.querySelector('.tag')?.textContent.trim()).toBe('Current');
    expect(rows[1]?.querySelector('.tag')).toBeNull();
    expect(rows[2]?.querySelector('.tag')?.textContent.trim()).toBe('Viewing');
    expect(rows[2]?.getAttribute('aria-current')).toBe('true');
    expect(rows[0]?.textContent).toContain('Pin change: 2 tasks');
  });

  it('offers Restore only on versions that are not current', async () => {
    await render();

    expect(root.querySelector(`[aria-label="Restore Version 3"]`)).toBeNull();
    expect(root.querySelector(`[aria-label="Restore Version 2"]`)).not.toBeNull();
  });

  it('asks to view a version', async () => {
    await render();

    byLabel('View Version 2').click();

    expect(viewed).toEqual(['33333333-3333-3333-3333-333333333332']);
  });

  it('compares the version before the current one with the current one by default', async () => {
    await render();

    byText('Compare')?.click();

    expect(compared).toEqual([
      { fromId: '33333333-3333-3333-3333-333333333332', toId: VERSION_ID },
    ]);
  });

  it('refuses to compare a version with itself and says why', async () => {
    await render();
    const to = requireElement(root, 'rm-select-field:nth-of-type(2) select', HTMLSelectElement);
    to.value = '33333333-3333-3333-3333-333333333332';
    to.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    byText('Compare')?.click();

    expect(compared).toEqual([]);
    expect(root.querySelector('[role="alert"], .error, [id$="-error"]')).not.toBeNull();
  });

  it('explains why compare is unavailable with only one version', async () => {
    await render({ versions: [versionList().versions[2]] });

    expect(root.querySelector('select')).toBeNull();
    expect(root.querySelector('.note')?.textContent).toContain('version');
    byText('Compare')?.click();
    expect(compared).toEqual([]);
  });

  it('asks before restoring, focusing Cancel, and emits only on confirmation', async () => {
    await render();

    byLabel('Restore Version 1').click();
    await fixture.whenStable();

    expect(root.querySelector('.confirm-heading')?.textContent).toContain('1');
    expect(document.activeElement).toBe(root.querySelector('[data-confirm-cancel]'));
    expect(restored).toEqual([]);

    root.querySelector<HTMLButtonElement>('[data-confirm-restore]')?.click();
    expect(restored).toEqual([OLDER_VERSION_ID]);
  });

  it('cancels the restore question and returns focus to the Restore button', async () => {
    await render();
    byLabel('Restore Version 1').click();
    await fixture.whenStable();

    root.querySelector<HTMLButtonElement>('[data-confirm-cancel]')?.click();
    await fixture.whenStable();

    expect(root.querySelector('.confirm')).toBeNull();
    expect(document.activeElement).toBe(byLabel('Restore Version 1'));
    expect(restored).toEqual([]);
  });

  it('shows a restore error and offers Reload when the plan moved on', async () => {
    await render({ restoreState: 'error', restoreError: 'The plan changed.', restoreStale: true });

    expect(root.querySelector('[role="alert"]')?.textContent).toContain('The plan changed.');
    byText('Reload')?.click();
    expect(retries).toBe(1);
  });

  it('shows skeleton rows while loading and an error with retry when the list failed', async () => {
    await render({ viewState: 'loading' });
    expect(root.querySelector('rm-skeleton-rows')).not.toBeNull();

    fixture.componentRef.setInput('viewState', 'failed');
    await fixture.whenStable();
    root.querySelector<HTMLButtonElement>('rm-error-state button')?.click();

    expect(retries).toBe(1);
  });

  it('closes from the footer', async () => {
    await render();
    let closed = 0;
    fixture.componentInstance.closed.subscribe(() => closed++);

    byText('Close')?.click();

    expect(closed).toBe(1);
  });
});
