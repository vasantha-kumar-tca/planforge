import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type OpenItems } from '../../data-access/blueprint-review.store';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { ApproveOpenItemsDialogComponent } from './approve-open-items-dialog.component';

const everything: OpenItems = {
  gaps: [techChoice({ potentialGap: true })],
  unreviewed: [databaseChoice()],
  swaps: [{ layer: 'Hosting', from: 'Azure App Service', to: 'AWS' }],
};

describe('ApproveOpenItemsDialogComponent', () => {
  async function render(
    items: OpenItems = everything,
  ): Promise<ComponentFixture<ApproveOpenItemsDialogComponent>> {
    const fixture = TestBed.createComponent(ApproveOpenItemsDialogComponent);
    fixture.componentRef.setInput('items', items);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (found === undefined) {
      throw new Error(`No ${label} button.`);
    }
    return found;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('lists the gaps, the technologies not reviewed and the swaps that will be applied', async () => {
    const fixture = await render();

    const lines = Array.from(root(fixture).querySelectorAll('li')).map((line) => line.textContent);
    expect(lines).toEqual([
      'Potential gap: Hosting, Azure App Service',
      '1 technology not marked as reviewed: Database',
      'Swap will be applied: Hosting, Azure App Service to AWS',
    ]);
    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Approve with open items?',
    );
  });

  it('names three unreviewed layers and counts the rest', async () => {
    const layers = ['A', 'B', 'C', 'D', 'E'].map((layer) => databaseChoice({ layer }));
    const fixture = await render({ gaps: [], unreviewed: layers, swaps: [] });

    expect(requireElement(root(fixture), 'li', HTMLElement).textContent).toBe(
      '5 technologies not marked as reviewed: A, B, C and 2 more',
    );
  });

  it('puts focus on Keep reviewing, the safe choice', async () => {
    const fixture = await render();

    expect(document.activeElement).toBe(button(fixture, 'Keep reviewing'));
  });

  it('reports the choice made', async () => {
    const fixture = await render();
    const kept = vi.fn();
    const approved = vi.fn();
    fixture.componentInstance.keepReviewing.subscribe(kept);
    fixture.componentInstance.approved.subscribe(approved);

    button(fixture, 'Keep reviewing').click();
    button(fixture, 'Approve anyway').click();

    expect(kept).toHaveBeenCalledOnce();
    expect(approved).toHaveBeenCalledOnce();
  });

  it('is cancelled by Escape', async () => {
    const fixture = await render();
    const cancelled = vi.fn();
    fixture.componentInstance.cancelled.subscribe(cancelled);

    requireElement(root(fixture), 'dialog', HTMLDialogElement).dispatchEvent(
      new Event('cancel', { cancelable: true }),
    );

    expect(cancelled).toHaveBeenCalledOnce();
  });
});
