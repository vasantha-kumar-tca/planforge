import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { techChoice } from '../../testing/planning.testing';
import { BlueprintChoiceDialogComponent } from './blueprint-choice-dialog.component';

describe('BlueprintChoiceDialogComponent', () => {
  async function render(
    overrides: Partial<{
      open: boolean;
      choice: TechChoice | null;
      swap: ChoiceSwap | null;
      reviewed: boolean;
      readOnly: boolean;
      disabled: boolean;
    }> = {},
  ): Promise<ComponentFixture<BlueprintChoiceDialogComponent>> {
    const fixture = TestBed.createComponent(BlueprintChoiceDialogComponent);
    fixture.componentRef.setInput('open', overrides.open ?? true);
    fixture.componentRef.setInput('choice', overrides.choice ?? techChoice());
    fixture.componentRef.setInput('swap', overrides.swap ?? null);
    fixture.componentRef.setInput('reviewed', overrides.reviewed ?? false);
    fixture.componentRef.setInput('readOnly', overrides.readOnly ?? false);
    fixture.componentRef.setInput('disabled', overrides.disabled ?? false);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the choice details and the review actions', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'rm-choice-details', HTMLElement).textContent).toContain(
      'Azure App Service',
    );
    expect(root(fixture).querySelector('rm-choice-details-footer')).not.toBeNull();
  });

  it('hides the review actions for a read-only blueprint', async () => {
    const fixture = await render({ readOnly: true });

    expect(root(fixture).querySelector('rm-choice-details-footer')).toBeNull();
    expect(root(fixture).querySelector('rm-choice-details')).not.toBeNull();
  });

  it('emits the layer when the review checkbox or the swap button is pressed', async () => {
    const fixture = await render();
    const toggled: string[] = [];
    const swapped: string[] = [];
    fixture.componentInstance.toggleReviewed.subscribe((layer) => toggled.push(layer));
    fixture.componentInstance.swapRequested.subscribe((layer) => swapped.push(layer));

    requireElement(root(fixture), 'rm-choice-details-footer input', HTMLInputElement).click();
    requireElement(root(fixture), 'rm-choice-details-footer button', HTMLButtonElement).click();

    expect(toggled).toEqual(['Hosting']);
    expect(swapped).toEqual(['Hosting']);
  });

  it('emits closed when the dialog is dismissed', async () => {
    const fixture = await render();
    const closed: unknown[] = [];
    fixture.componentInstance.closed.subscribe(() => closed.push(null));

    requireElement(root(fixture), 'rm-dialog dialog', HTMLDialogElement).dispatchEvent(
      new Event('cancel', { cancelable: true }),
    );

    expect(closed).toHaveLength(1);
  });
});
