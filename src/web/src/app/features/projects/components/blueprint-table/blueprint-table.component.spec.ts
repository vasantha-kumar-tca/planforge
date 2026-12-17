import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap } from '../../models/planning.model';
import { databaseChoice, externalReference, techChoice } from '../../testing/planning.testing';
import { BlueprintTableComponent } from './blueprint-table.component';

const hostingSwap: ChoiceSwap = {
  layer: 'Hosting',
  technology: 'AWS',
  skillName: 'Amazon Web Services',
  mandatedSwapConfirmed: true,
};

describe('BlueprintTableComponent', () => {
  async function render(
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<BlueprintTableComponent>> {
    const fixture = TestBed.createComponent(BlueprintTableComponent);
    fixture.componentRef.setInput('choices', [
      techChoice({ potentialGap: true }),
      databaseChoice(),
    ]);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function rows(fixture: ComponentFixture<unknown>): HTMLElement[] {
    return Array.from(root(fixture).querySelectorAll<HTMLElement>('tbody tr'));
  }

  function technologyButton(fixture: ComponentFixture<unknown>, layer: string): HTMLButtonElement {
    return requireElement(root(fixture), `button[data-layer="${layer}"]`, HTMLButtonElement);
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    return requireElement(root(fixture), `button[aria-label="${label}"]`, HTMLButtonElement);
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('is a captioned table with column headers and the layer as row header', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'caption', HTMLElement).textContent.trim()).toBe(
      'Technology blueprint',
    );
    const headers = Array.from(root(fixture).querySelectorAll('thead th')).map((cell) =>
      cell.textContent.replace(/\s+/g, ' ').trim(),
    );
    expect(headers).toEqual([
      'Reviewed',
      'Layer',
      'Technology',
      'Source',
      'HoldersPool holders',
      'Why',
      'Actions',
    ]);
    expect(rows(fixture)).toHaveLength(2);
    expect(root(fixture).querySelector('tbody th')?.getAttribute('role')).toBe('rowheader');
  });

  it('shows the short Holders header to the eye and the full name to a screen reader', async () => {
    const fixture = await render();

    const header = requireElement(root(fixture), 'th.holders', HTMLElement);
    expect(requireElement(header, '[aria-hidden="true"]', HTMLElement).textContent).toBe('Holders');
    expect(requireElement(header, '.visually-hidden', HTMLElement).textContent).toBe(
      'Pool holders',
    );
  });

  it('shows the technology as the row button with the potential gap beside it', async () => {
    const fixture = await render();

    expect(rows(fixture)[0]?.textContent).toContain('Azure App Service');
    expect(rows(fixture)[0]?.textContent).toContain('Potential gap');
    expect(rows(fixture)[1]?.querySelector('rm-status-chip')).toBeNull();
  });

  it('asks for the details of the layer whose technology is pressed', async () => {
    const fixture = await render();
    const requested: string[] = [];
    fixture.componentInstance.detailsRequested.subscribe((layer) => requested.push(layer));

    technologyButton(fixture, 'Database').click();

    expect(requested).toEqual(['Database']);
  });

  it('marks the open layer as expanded and highlights its row', async () => {
    const fixture = await render({ selectedLayer: 'Database' });

    expect(technologyButton(fixture, 'Database').getAttribute('aria-expanded')).toBe('true');
    expect(technologyButton(fixture, 'Hosting').getAttribute('aria-expanded')).toBe('false');
    expect(rows(fixture)[1]?.classList).toContain('is-selected');
  });

  it('points the open row button at the details panel, and no other', async () => {
    const fixture = await render({ selectedLayer: 'Database', panelId: 'details-panel' });

    expect(technologyButton(fixture, 'Database').getAttribute('aria-controls')).toBe(
      'details-panel',
    );
    expect(technologyButton(fixture, 'Hosting').hasAttribute('aria-controls')).toBe(false);
  });

  it('names each checkbox after its layer and reports the toggle', async () => {
    const fixture = await render({ reviewed: ['Database'] });
    const toggled: string[] = [];
    fixture.componentInstance.toggleReviewed.subscribe((layer) => toggled.push(layer));

    const boxes = Array.from(
      root(fixture).querySelectorAll<HTMLInputElement>('input[type="checkbox"]'),
    );
    const checkedBefore = boxes.map((box) => box.checked);
    boxes[0]?.click();

    expect(boxes.map((box) => box.getAttribute('aria-label'))).toEqual([
      'Reviewed: Hosting',
      'Reviewed: Database',
    ]);
    expect(checkedBefore).toEqual([false, true]);
    expect(toggled).toEqual(['Hosting']);
  });

  it('shows a pending swap as the user choice, without holders', async () => {
    const fixture = await render({ swaps: [hostingSwap] });

    const first = rows(fixture).at(0);
    expect(first?.textContent).toContain('AWS');
    expect(first?.textContent).toContain('Swap pending');
    expect(first?.textContent).toContain('Your choice');
    expect(first?.querySelector('td.holders')?.textContent).toContain('–');
    expect(button(fixture, 'Edit swap for Hosting')).toBeTruthy();
  });

  it('asks to swap from the row button and to undo a swap from the menu', async () => {
    const fixture = await render({ swaps: [hostingSwap] });
    const swapped: string[] = [];
    const undone: string[] = [];
    fixture.componentInstance.swap.subscribe((layer) => swapped.push(layer));
    fixture.componentInstance.undoSwap.subscribe((layer) => undone.push(layer));

    button(fixture, 'Edit swap for Hosting').click();
    button(fixture, 'More actions for Hosting').click();
    await fixture.whenStable();
    const items = Array.from(
      root(fixture).querySelectorAll<HTMLButtonElement>('[role="menuitem"]'),
    );
    items[3]?.click();

    expect(items.map((item) => item.textContent.trim())).toEqual([
      'Open details',
      'Edit swap',
      'Mark as reviewed',
      'Undo swap',
    ]);
    expect(swapped).toEqual(['Hosting']);
    expect(undone).toEqual(['Hosting']);
  });

  it('opens the details from the menu', async () => {
    const fixture = await render();
    const requested: string[] = [];
    fixture.componentInstance.detailsRequested.subscribe((layer) => requested.push(layer));

    button(fixture, 'More actions for Database').click();
    await fixture.whenStable();
    root(fixture).querySelector<HTMLButtonElement>('[role="menuitem"]')?.click();

    expect(requested).toEqual(['Database']);
  });

  it('has no checkboxes or actions when read-only, but keeps the details button', async () => {
    const fixture = await render({ readOnly: true });

    expect(root(fixture).querySelector('input')).toBeNull();
    expect(root(fixture).querySelector('rm-overflow-menu')).toBeNull();
    expect(technologyButton(fixture, 'Hosting')).toBeTruthy();
    expect(root(fixture).querySelector('.reviewed-head .visually-hidden')?.textContent).toBe(
      'Reviewed',
    );
  });

  it('keeps the marks and the actions in place but unusable while disabled', async () => {
    const fixture = await render({ reviewed: ['Database'], disabled: true });
    const toggled = vi.fn();
    fixture.componentInstance.toggleReviewed.subscribe(toggled);

    const boxes = Array.from(
      root(fixture).querySelectorAll<HTMLInputElement>('input[type="checkbox"]'),
    );
    boxes[0]?.click();

    expect(boxes.map((box) => box.disabled)).toEqual([true, true]);
    expect(boxes.map((box) => box.checked)).toEqual([false, true]);
    expect(button(fixture, 'Swap Hosting').disabled).toBe(true);
    expect(button(fixture, 'Swap Hosting').getAttribute('aria-disabled')).toBe('true');
    expect(button(fixture, 'More actions for Hosting').disabled).toBe(true);
    expect(technologyButton(fixture, 'Hosting').disabled).toBe(false);
    expect(toggled).not.toHaveBeenCalled();
  });

  it('moves focus to the technology button of a layer', async () => {
    const fixture = await render();
    document.body.append(root(fixture));

    fixture.componentInstance.focusTechnology('Database');

    expect(document.activeElement).toBe(technologyButton(fixture, 'Database'));
  });

  it('says how many documentation pages a choice cites under Why, and nothing at none', async () => {
    const fixture = await render({
      choices: [
        techChoice({ layer: 'Hosting', references: [externalReference()] }),
        techChoice({ layer: 'Cache', references: [externalReference(), externalReference()] }),
        databaseChoice({ references: [] }),
      ],
    });

    const notes = rows(fixture).map(
      (row) => row.querySelector('.docs')?.textContent.replaceAll(/\s+/g, ' ').trim() ?? '',
    );
    expect(notes).toEqual(['1 doc page cited', '2 doc pages cited', '']);
  });
});

describe('BlueprintTableComponent diagram link', () => {
  async function render(): Promise<ComponentFixture<BlueprintTableComponent>> {
    const fixture = TestBed.createComponent(BlueprintTableComponent);
    fixture.componentRef.setInput('choices', [techChoice(), databaseChoice()]);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  afterEach(() => {
    vi.restoreAllMocks();
    document.body.replaceChildren();
  });

  it('marks the highlighted row as selected', async () => {
    const fixture = await render();
    fixture.componentRef.setInput('highlightedLayer', 'Database');
    await fixture.whenStable();

    const rows = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    expect(rows.map((row) => row.classList.contains('is-selected'))).toEqual([false, true]);
  });

  it('reveals a row by scrolling it into view and focusing its technology button', async () => {
    const fixture = await render();
    const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');

    fixture.componentInstance.revealRow('Database');

    expect(scrollIntoView).toHaveBeenCalledOnce();
    expect(scrollIntoView).toHaveBeenCalledWith(expect.objectContaining({ block: 'nearest' }));
    expect(document.activeElement?.getAttribute('data-layer')).toBe('Database');
  });
});
