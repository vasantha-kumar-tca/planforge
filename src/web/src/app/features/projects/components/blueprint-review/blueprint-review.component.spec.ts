import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap } from '../../models/planning.model';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { BlueprintReviewComponent } from './blueprint-review.component';

interface Inputs {
  swaps?: readonly ChoiceSwap[];
  busy?: boolean;
  error?: string | null;
  needsRefresh?: boolean;
}

describe('BlueprintReviewComponent', () => {
  async function render(inputs: Inputs = {}): Promise<ComponentFixture<BlueprintReviewComponent>> {
    const fixture = TestBed.createComponent(BlueprintReviewComponent);
    fixture.componentRef.setInput('choices', [techChoice(), databaseChoice()]);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('labels the list of choices', async () => {
    const fixture = await render();

    expect(
      requireElement(root(fixture), 'ul.choices', HTMLElement).getAttribute('aria-label'),
    ).toBe('Technology choices');
  });

  function buttonIn(scope: ParentNode, label: string): HTMLButtonElement | undefined {
    return Array.from(scope.querySelectorAll<HTMLButtonElement>('button')).find((candidate) =>
      candidate.textContent.includes(label),
    );
  }

  async function press(
    fixture: ComponentFixture<unknown>,
    scope: ParentNode,
    label: string,
  ): Promise<void> {
    const button = buttonIn(scope, label);
    if (button === undefined) {
      throw new Error(`No button "${label}".`);
    }
    button.click();
    await fixture.whenStable();
  }

  async function fillSwapDialog(
    fixture: ComponentFixture<unknown>,
    technology: string,
    skill: string,
  ): Promise<void> {
    const fields = Array.from(
      root(fixture).querySelectorAll<HTMLInputElement>('rm-swap-choice-dialog input'),
    );
    for (const [index, value] of [technology, skill].entries()) {
      const field = fields.at(index);
      if (field === undefined) {
        throw new Error('The swap dialog is not open.');
      }
      field.value = value;
      field.dispatchEvent(new Event('input'));
    }
    requireElement(
      root(fixture),
      'rm-swap-choice-dialog button[type="submit"]',
      HTMLButtonElement,
    ).click();
    await fixture.whenStable();
  }

  function confirmDialog(fixture: ComponentFixture<unknown>): HTMLDialogElement {
    return requireElement(root(fixture), 'rm-confirm-dialog dialog', HTMLDialogElement);
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the heading, intro and every choice in order', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h3', HTMLElement).textContent.trim()).toBe(
      'Review the technology blueprint',
    );
    expect(root(fixture).textContent).toContain('Check each choice.');
    const layers = Array.from(root(fixture).querySelectorAll('h4')).map((h) => h.textContent);
    expect(layers).toEqual(['Hosting', 'Database']);
  });

  it('asks to approve', async () => {
    const fixture = await render();
    let approvals = 0;
    fixture.componentInstance.approveRequested.subscribe(() => approvals++);

    await press(fixture, root(fixture), 'Approve blueprint');

    expect(approvals).toBe(1);
  });

  it('shows Approving while busy and hides the count line without swaps', async () => {
    const fixture = await render({ busy: true });

    expect(root(fixture).textContent).toContain('Approving…');
    expect(root(fixture).querySelector('.count')).toBeNull();
  });

  it('counts the pending swaps', async () => {
    const swap: ChoiceSwap = {
      layer: 'Database',
      technology: 'MongoDB',
      skillName: 'MongoDB',
      mandatedSwapConfirmed: false,
    };
    const one = await render({ swaps: [swap] });
    const two = await render({ swaps: [swap, { ...swap, layer: 'Hosting' }] });

    expect(root(one).textContent).toContain('1 swap pending');
    expect(root(two).textContent).toContain('2 swaps pending');
  });

  describe('swapping a choice that is not Mandated', () => {
    it('adds the swap without a confirmation and returns focus to its button', async () => {
      const fixture = await render();
      const swaps: ChoiceSwap[] = [];
      fixture.componentInstance.swapAdded.subscribe((swap) => swaps.push(swap));

      await press(fixture, root(fixture), 'Swap Database');
      await fillSwapDialog(fixture, 'MongoDB', 'MongoDB');

      expect(swaps).toEqual([
        {
          layer: 'Database',
          technology: 'MongoDB',
          skillName: 'MongoDB',
          mandatedSwapConfirmed: false,
        },
      ]);
      expect(confirmDialog(fixture).open).toBe(false);
      expect(root(fixture).querySelector('rm-swap-choice-dialog')).toBeNull();
    });

    it('adds nothing when the dialog is cancelled', async () => {
      const fixture = await render();
      const swaps: ChoiceSwap[] = [];
      fixture.componentInstance.swapAdded.subscribe((swap) => swaps.push(swap));

      await press(fixture, root(fixture), 'Swap Database');
      await press(
        fixture,
        requireElement(root(fixture), 'rm-swap-choice-dialog', HTMLElement),
        'Cancel',
      );

      expect(swaps).toEqual([]);
      expect(root(fixture).querySelector('rm-swap-choice-dialog')).toBeNull();
    });
  });

  describe('swapping a Mandated choice', () => {
    async function saveHostingSwap(fixture: ComponentFixture<unknown>): Promise<void> {
      await press(fixture, root(fixture), 'Swap Hosting');
      await fillSwapDialog(fixture, 'AWS', 'AWS');
    }

    it('opens the confirmation and adds nothing yet', async () => {
      const fixture = await render();
      const swaps: ChoiceSwap[] = [];
      fixture.componentInstance.swapAdded.subscribe((swap) => swaps.push(swap));

      await saveHostingSwap(fixture);

      expect(confirmDialog(fixture).open).toBe(true);
      expect(confirmDialog(fixture).textContent).toContain(
        'Replace Mandated technology Azure App Service?',
      );
      expect(confirmDialog(fixture).textContent).toContain(
        'Your requirements mandate Azure App Service. If you approve, the blueprint uses AWS instead',
      );
      expect(swaps).toEqual([]);
    });

    it('adds the swap as confirmed only after Replace Mandated choice', async () => {
      const fixture = await render();
      const swaps: ChoiceSwap[] = [];
      fixture.componentInstance.swapAdded.subscribe((swap) => swaps.push(swap));

      await saveHostingSwap(fixture);
      await press(fixture, confirmDialog(fixture), 'Replace Mandated choice');

      expect(swaps).toEqual([
        { layer: 'Hosting', technology: 'AWS', skillName: 'AWS', mandatedSwapConfirmed: true },
      ]);
      expect(confirmDialog(fixture).open).toBe(false);
    });

    it('adds nothing when the confirmation is cancelled', async () => {
      const fixture = await render();
      const swaps: ChoiceSwap[] = [];
      fixture.componentInstance.swapAdded.subscribe((swap) => swaps.push(swap));

      await saveHostingSwap(fixture);
      await press(fixture, confirmDialog(fixture), 'Cancel');

      expect(swaps).toEqual([]);
      expect(confirmDialog(fixture).open).toBe(false);
    });
  });

  it('asks to undo a pending swap', async () => {
    const fixture = await render({
      swaps: [
        {
          layer: 'Database',
          technology: 'MongoDB',
          skillName: 'MongoDB',
          mandatedSwapConfirmed: false,
        },
      ],
    });
    const undone: string[] = [];
    fixture.componentInstance.swapUndone.subscribe((layer) => undone.push(layer));

    await press(fixture, root(fixture), 'Undo swap');

    expect(undone).toEqual(['Database']);
  });

  describe('when approval failed', () => {
    it('shows the error as an alert without a refresh button', async () => {
      const fixture = await render({ error: 'Could not approve the blueprint.' });

      const alert = requireElement(root(fixture), '[role="alert"]', HTMLElement);
      expect(alert.textContent).toContain('Could not approve the blueprint.');
      expect(buttonIn(alert, 'Refresh blueprint')).toBeUndefined();
    });

    it('offers Refresh blueprint when the blueprint changed', async () => {
      const fixture = await render({ error: 'The blueprint changed.', needsRefresh: true });
      let refreshes = 0;
      fixture.componentInstance.refreshRequested.subscribe(() => refreshes++);

      await press(
        fixture,
        requireElement(root(fixture), '[role="alert"]', HTMLElement),
        'Refresh blueprint',
      );

      expect(refreshes).toBe(1);
    });
  });
});
