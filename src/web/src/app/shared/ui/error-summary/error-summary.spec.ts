import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { ErrorSummary, type ErrorSummaryItem } from './error-summary';

const items: ErrorSummaryItem[] = [
  { message: 'Enter a name.', targetId: 'member-name' },
  { message: 'Skill 2: Enter a skill name.', targetId: 'skill-2-name' },
  { message: 'The request could not be read.', targetId: null },
];

describe('ErrorSummary', () => {
  let fixture: ComponentFixture<ErrorSummary>;
  let field: HTMLInputElement;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  async function render(summaryItems: ErrorSummaryItem[]): Promise<void> {
    fixture = TestBed.createComponent(ErrorSummary);
    fixture.componentRef.setInput('heading', 'The team member was not saved');
    fixture.componentRef.setInput('items', summaryItems);
    await fixture.whenStable();
  }

  beforeEach(() => {
    field = document.createElement('input');
    field.id = 'member-name';
    document.body.appendChild(field);
  });

  afterEach(() => {
    field.remove();
  });

  it('renders nothing while there are no errors', async () => {
    await render([]);

    expect(root().querySelector('.panel')).toBeNull();
  });

  it('is named by its heading', async () => {
    await render(items);

    const panel = root().querySelector('.panel');
    const heading = root().querySelector('h2');

    expect(heading?.textContent).toBe('The team member was not saved');
    expect(panel?.getAttribute('aria-labelledby')).toBe(heading?.id);
    expect(panel?.getAttribute('tabindex')).toBe('-1');
  });

  it('is not a live region, because it is focused instead', async () => {
    await render(items);

    expect(root().querySelector('[role="status"], [role="alert"], [aria-live]')).toBeNull();
  });

  it('lists field items as buttons and other items as plain text', async () => {
    await render(items);

    const buttons = Array.from(root().querySelectorAll('button')).map((b) => b.textContent.trim());
    const listItems = Array.from(root().querySelectorAll('li'));

    expect(buttons).toEqual(['Enter a name.', 'Skill 2: Enter a skill name.']);
    expect(listItems).toHaveLength(3);
    expect(listItems[2]?.querySelector('button')).toBeNull();
    expect(listItems[2]?.textContent.trim()).toBe('The request could not be read.');
  });

  it('moves focus to the field when an item is activated', async () => {
    await render(items);

    root().querySelector('button')?.click();

    expect(document.activeElement).toBe(field);
  });

  it('does nothing when the target field is not in the page', async () => {
    await render(items);
    requireElement(root(), 'li:nth-child(2) button', HTMLButtonElement).click();

    expect(document.activeElement).not.toBe(field);
  });

  it('takes focus on the panel when focus() is called', async () => {
    await render(items);

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(root().querySelector('.panel'));
  });

  it('ignores focus() while there are no errors', async () => {
    await render([]);

    expect(() => {
      fixture.componentInstance.focus();
    }).not.toThrow();
  });
});
