import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { ChoiceDetailsFooterComponent } from './choice-details-footer.component';

describe('ChoiceDetailsFooterComponent', () => {
  async function render(
    reviewed: boolean,
    isSwapped: boolean,
    disabled = false,
  ): Promise<ComponentFixture<ChoiceDetailsFooterComponent>> {
    const fixture = TestBed.createComponent(ChoiceDetailsFooterComponent);
    fixture.componentRef.setInput('layer', 'Hosting');
    fixture.componentRef.setInput('reviewed', reviewed);
    fixture.componentRef.setInput('isSwapped', isSwapped);
    fixture.componentRef.setInput('disabled', disabled);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('has a checkbox named after the layer that shows whether it is reviewed', async () => {
    const fixture = await render(true, false);

    const box = requireElement(root(fixture), 'input[type="checkbox"]', HTMLInputElement);
    expect(box.getAttribute('aria-label')).toBe('Reviewed: Hosting');
    expect(box.checked).toBe(true);
  });

  it('reports the review toggle', async () => {
    const fixture = await render(false, false);
    const toggled = vi.fn();
    fixture.componentInstance.toggleReviewed.subscribe(toggled);

    requireElement(root(fixture), 'input', HTMLInputElement).click();

    expect(toggled).toHaveBeenCalledOnce();
  });

  it('offers to swap and reports the press', async () => {
    const fixture = await render(false, false);
    const swapped = vi.fn();
    fixture.componentInstance.swap.subscribe(swapped);
    const button = requireElement(root(fixture), 'button', HTMLButtonElement);

    button.click();

    expect(button.textContent.trim()).toBe('Swap technology');
    expect(swapped).toHaveBeenCalledOnce();
  });

  it('offers to edit the swap that was already made', async () => {
    const fixture = await render(false, true);

    expect(requireElement(root(fixture), 'button', HTMLButtonElement).textContent.trim()).toBe(
      'Edit swap',
    );
  });

  it('keeps both actions in place but unusable while disabled', async () => {
    const fixture = await render(true, false, true);
    const swapped = vi.fn();
    fixture.componentInstance.swap.subscribe(swapped);
    const button = requireElement(root(fixture), 'button', HTMLButtonElement);

    button.click();

    expect(requireElement(root(fixture), 'input', HTMLInputElement).disabled).toBe(true);
    expect(requireElement(root(fixture), 'input', HTMLInputElement).checked).toBe(true);
    expect(button.getAttribute('aria-disabled')).toBe('true');
    expect(swapped).not.toHaveBeenCalled();
  });
});
