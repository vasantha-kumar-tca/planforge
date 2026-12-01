import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap } from '../../models/planning.model';
import { techChoice } from '../../testing/planning.testing';
import { SwapChoiceDialogComponent, type SwapDraft } from './swap-choice-dialog.component';

describe('SwapChoiceDialogComponent', () => {
  async function render(
    pending: ChoiceSwap | null = null,
  ): Promise<ComponentFixture<SwapChoiceDialogComponent>> {
    const fixture = TestBed.createComponent(SwapChoiceDialogComponent);
    fixture.componentRef.setInput('choice', techChoice());
    fixture.componentRef.setInput('pending', pending);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function inputs(fixture: ComponentFixture<unknown>): HTMLInputElement[] {
    return Array.from(root(fixture).querySelectorAll('input'));
  }

  function type(field: HTMLInputElement | undefined, value: string): void {
    if (field === undefined) {
      throw new Error('The field is missing.');
    }
    field.value = value;
    field.dispatchEvent(new Event('input'));
  }

  async function save(fixture: ComponentFixture<unknown>): Promise<void> {
    requireElement(root(fixture), 'button[type="submit"]', HTMLButtonElement).click();
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('names the layer and the current choice and puts focus on Technology', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Swap Hosting technology',
    );
    expect(root(fixture).textContent).toContain('Current choice: Azure App Service (Mandated).');
    expect(document.activeElement).toBe(inputs(fixture)[0]);
  });

  it('hands back the trimmed technology and skill for the layer', async () => {
    const fixture = await render();
    const drafts: SwapDraft[] = [];
    fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));

    type(inputs(fixture)[0], '  AWS ');
    type(inputs(fixture)[1], 'Amazon Web Services');
    await save(fixture);

    expect(drafts).toEqual([
      { layer: 'Hosting', technology: 'AWS', skillName: 'Amazon Web Services' },
    ]);
  });

  it('asks for both fields and saves nothing while one is empty', async () => {
    const fixture = await render();
    const drafts: SwapDraft[] = [];
    fixture.componentInstance.saved.subscribe((draft) => drafts.push(draft));

    type(inputs(fixture)[0], 'AWS');
    await save(fixture);

    expect(root(fixture).textContent).toContain('Enter a skill name.');
    expect(root(fixture).textContent).not.toContain('Enter a technology.');
    expect(drafts).toEqual([]);
  });

  it('starts from the pending swap when editing it', async () => {
    const fixture = await render({
      layer: 'Hosting',
      technology: 'AWS',
      skillName: 'AWS Cloud',
      mandatedSwapConfirmed: true,
    });

    expect(inputs(fixture).map((field) => field.value)).toEqual(['AWS', 'AWS Cloud']);
  });

  it('is cancelled by the Cancel button', async () => {
    const fixture = await render();
    let cancelled = 0;
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);

    const cancel = Array.from(root(fixture).querySelectorAll('button')).find((button) =>
      button.textContent.includes('Cancel'),
    );
    cancel?.click();

    expect(cancelled).toBe(1);
  });
});
