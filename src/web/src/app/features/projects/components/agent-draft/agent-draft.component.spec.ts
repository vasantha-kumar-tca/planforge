import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { AgentDraftComponent } from './agent-draft.component';

describe('AgentDraftComponent', () => {
  async function render(lines: readonly string[]): Promise<HTMLElement> {
    const fixture: ComponentFixture<AgentDraftComponent> =
      TestBed.createComponent(AgentDraftComponent);
    fixture.componentRef.setInput('lines', lines);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the lines in order, marked as a draft', async () => {
    const root = await render(['Set up CI', 'Write the API']);

    expect(root.querySelector('.label')?.textContent).toBe('Draft');
    expect(root.querySelector('.text')?.textContent).toBe('Set up CI\nWrite the API');
  });

  it('is a closed disclosure by default, so the text does not grow the page', async () => {
    const root = await render(['Set up CI']);

    const details = root.querySelector('details');
    expect(details?.open).toBe(false);
    expect(details?.querySelector('summary')?.textContent).toContain('Draft');
    expect(details?.querySelector('.body .text')?.textContent).toBe('Set up CI');
  });

  it('keeps the text in a keyboard-reachable scroll area inside the disclosure', async () => {
    const root = await render(['Set up CI', 'Write the API']);

    const body = root.querySelector('details .body');
    expect(body?.getAttribute('tabindex')).toBe('0');
    expect(body?.querySelector('.text')?.textContent).toBe('Set up CI\nWrite the API');
  });

  it('shows an HTML payload literally', async () => {
    const root = await render(['<img src=x onerror=alert(1)><b>bold</b>']);

    expect(root.querySelector('img')).toBeNull();
    expect(root.querySelector('b')).toBeNull();
    expect(root.querySelector('.text')?.textContent).toBe(
      '<img src=x onerror=alert(1)><b>bold</b>',
    );
  });

  it('is not a live region', async () => {
    const root = await render(['text']);

    expect(root.querySelector('[aria-live], [role="status"], [role="alert"]')).toBeNull();
  });

  it('shows nothing without text', async () => {
    const root = await render(['', '  ']);

    expect(root.querySelector('.draft')).toBeNull();
  });
});
