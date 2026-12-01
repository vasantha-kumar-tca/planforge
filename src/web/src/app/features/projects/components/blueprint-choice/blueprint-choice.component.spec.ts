import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { BlueprintChoiceComponent } from './blueprint-choice.component';

interface Inputs {
  choice: TechChoice;
  swap?: ChoiceSwap | null;
  readOnly?: boolean;
  busy?: boolean;
}

const pendingSwap: ChoiceSwap = {
  layer: 'Database',
  technology: 'MongoDB',
  skillName: 'MongoDB',
  mandatedSwapConfirmed: false,
};

describe('BlueprintChoiceComponent', () => {
  async function render(inputs: Inputs): Promise<ComponentFixture<BlueprintChoiceComponent>> {
    const fixture = TestBed.createComponent(BlueprintChoiceComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(
    fixture: ComponentFixture<unknown>,
    label: string,
  ): HTMLButtonElement | undefined {
    return Array.from(root(fixture).querySelectorAll<HTMLButtonElement>('button')).find(
      (candidate) => candidate.textContent.includes(label),
    );
  }

  it('shows the layer, technology, origin, skill, holders and rationale', async () => {
    const fixture = await render({ choice: techChoice() });

    const text = root(fixture).textContent;
    expect(requireElement(root(fixture), 'h4', HTMLHeadingElement).textContent).toBe('Hosting');
    expect(text).toContain('Azure App Service');
    expect(text).toContain('Mandated');
    expect(text).toContain('Skill: Azure');
    expect(text).toContain('Pool holders: 2');
    expect(text).toContain('The requirements name Azure.');
    expect(root(fixture).querySelector('rm-potential-gap-badge')).toBeNull();
  });

  it('says No pool holders and shows the potential gap badge', async () => {
    const fixture = await render({
      choice: techChoice({ poolHolderCount: 0, potentialGap: true }),
    });

    expect(root(fixture).textContent).toContain('No pool holders');
    expect(root(fixture).querySelector('rm-potential-gap-badge')).not.toBeNull();
  });

  it('lists the evidence with its document and location', async () => {
    const fixture = await render({ choice: techChoice() });

    expect(requireElement(root(fixture), 'summary', HTMLElement).textContent).toBe('Evidence (1)');
    expect(requireElement(root(fixture), 'blockquote', HTMLElement).textContent).toBe(
      'The system must run on Azure.',
    );
    expect(root(fixture).textContent).toContain('spec.pdf, Page 2');
  });

  it('has no evidence section when there is none', async () => {
    const fixture = await render({ choice: databaseChoice() });

    expect(root(fixture).querySelector('details')).toBeNull();
  });

  it('asks to swap the layer', async () => {
    const fixture = await render({ choice: techChoice() });
    const layers: string[] = [];
    fixture.componentInstance.swapRequested.subscribe((layer) => layers.push(layer));

    button(fixture, 'Swap Hosting')?.click();

    expect(layers).toEqual(['Hosting']);
  });

  it('ignores the swap button while approving', async () => {
    const fixture = await render({ choice: techChoice(), busy: true });
    const layers: string[] = [];
    fixture.componentInstance.swapRequested.subscribe((layer) => layers.push(layer));

    const swap = button(fixture, 'Swap Hosting');
    swap?.click();

    expect(swap?.getAttribute('aria-disabled')).toBe('true');
    expect(layers).toEqual([]);
  });

  describe('with a pending swap', () => {
    it('shows the user choice without origin, count or gap', async () => {
      const fixture = await render({ choice: databaseChoice(), swap: pendingSwap });

      const text = root(fixture).textContent;
      expect(text).toContain('Your choice');
      expect(text).toContain('MongoDB');
      expect(text).toContain('Holder count and gap are known after you approve.');
      expect(text).toContain('replaces PostgreSQL (Pool-Aligned)');
    });

    it('headlines the new technology and hides the old facts', async () => {
      const fixture = await render({
        choice: databaseChoice({ potentialGap: true, rationale: 'Old rationale.' }),
        swap: pendingSwap,
      });

      const view = root(fixture);
      expect(requireElement(view, '.technology', HTMLElement).textContent).toBe('MongoDB');
      expect(view.querySelector('rm-origin-tag')).toBeNull();
      expect(view.querySelector('rm-potential-gap-badge')).toBeNull();
      expect(view.textContent).not.toContain('Pool holders');
      expect(view.textContent).not.toContain('Old rationale.');
      expect(view.textContent).toContain('Skill: MongoDB');
    });

    it('offers Edit swap and Undo swap', async () => {
      const fixture = await render({ choice: databaseChoice(), swap: pendingSwap });
      const edited: string[] = [];
      const undone: string[] = [];
      fixture.componentInstance.swapRequested.subscribe((layer) => edited.push(layer));
      fixture.componentInstance.swapUndone.subscribe((layer) => undone.push(layer));

      button(fixture, 'Edit swap')?.click();
      button(fixture, 'Undo swap')?.click();

      expect(edited).toEqual(['Database']);
      expect(undone).toEqual(['Database']);
    });
  });

  describe('read-only', () => {
    it('has no buttons and shows what a confirmed Mandated swap replaced', async () => {
      const fixture = await render({
        readOnly: true,
        choice: databaseChoice({
          technology: 'MongoDB',
          origin: 'Recommended',
          replaces: { technology: 'Azure SQL', origin: 'Mandated', mandatedSwapConfirmed: true },
        }),
      });

      expect(root(fixture).querySelector('button')).toBeNull();
      expect(root(fixture).textContent).toContain('replaces Azure SQL (Mandated)');
      expect(root(fixture).textContent).toContain('Mandated swap confirmed');
    });
  });
});
