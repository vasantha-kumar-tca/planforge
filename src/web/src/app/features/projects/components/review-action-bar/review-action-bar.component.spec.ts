import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { ReviewActionBarComponent } from './review-action-bar.component';

describe('ReviewActionBarComponent', () => {
  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<ReviewActionBarComponent>> {
    const fixture = TestBed.createComponent(ReviewActionBarComponent);
    fixture.componentRef.setInput('reviewedCount', 1);
    fixture.componentRef.setInput('total', 4);
    fixture.componentRef.setInput('swapCount', 0);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function buttonNamed(fixture: ComponentFixture<unknown>, name: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find((candidate) =>
      candidate.textContent.trim().startsWith(name),
    );
    if (found === undefined) {
      throw new Error(`No button named ${name}.`);
    }
    return found;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('says how many are reviewed and keeps the meter out of the accessibility tree', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), '.text', HTMLElement).textContent).toBe('1 of 4 reviewed');
    expect(requireElement(root(fixture), '.meter', HTMLElement).getAttribute('aria-hidden')).toBe(
      'true',
    );
  });

  it('adds the pending swaps to the progress text', async () => {
    const fixture = await render({ swapCount: 2 });

    expect(requireElement(root(fixture), '.text', HTMLElement).textContent).toBe(
      '1 of 4 reviewed · 2 swaps pending',
    );
  });

  it('asks to approve when the button is pressed', async () => {
    const fixture = await render();
    const approved = vi.fn();
    fixture.componentInstance.approve.subscribe(approved);

    buttonNamed(fixture, 'Approve blueprint').click();

    expect(approved).toHaveBeenCalledOnce();
  });

  it('shows the busy label and says it is busy while approving', async () => {
    const fixture = await render({ busy: true });

    const button = buttonNamed(fixture, 'Approving');
    expect(button.textContent).toContain('Approving…');
    expect(button.getAttribute('aria-busy')).toBe('true');
  });

  it('can move focus to the Approve button', async () => {
    const fixture = await render();
    document.body.append(root(fixture));

    fixture.componentInstance.focusApprove();

    expect(document.activeElement).toBe(buttonNamed(fixture, 'Approve blueprint'));
  });

  it('offers "Give feedback" before Approve and reports it', async () => {
    const fixture = await render();
    const discussed = vi.fn();
    fixture.componentInstance.discuss.subscribe(discussed);

    const names = Array.from(root(fixture).querySelectorAll('button')).map((button) =>
      button.textContent.trim(),
    );
    buttonNamed(fixture, 'Give feedback').click();

    expect(names).toEqual(['Give feedback', 'Approve blueprint']);
    expect(discussed).toHaveBeenCalledOnce();
  });

  it('keeps "Give feedback" from firing while the decision is applied', async () => {
    const fixture = await render({ busy: true });
    const discussed = vi.fn();
    fixture.componentInstance.discuss.subscribe(discussed);

    const button = buttonNamed(fixture, 'Give feedback');
    button.click();

    expect(button.getAttribute('aria-disabled')).toBe('true');
    expect(discussed).not.toHaveBeenCalled();
  });
});
