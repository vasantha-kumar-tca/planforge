import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../shared/ui/testing/dom.testing';
import { ThemeService } from '../theme.service';
import { ThemeToggleComponent } from './theme-toggle.component';

describe('ThemeToggleComponent', () => {
  let themes: ThemeService;

  async function render(compact = false): Promise<ComponentFixture<ThemeToggleComponent>> {
    const fixture = TestBed.createComponent(ThemeToggleComponent);
    fixture.componentRef.setInput('compact', compact);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    window.localStorage.clear();
    delete document.documentElement.dataset['theme'];
    themes = TestBed.inject(ThemeService);
    themes.set('system');
  });

  it('says which theme is current and cycles on click', async () => {
    const fixture = await render();

    const button = requireElement(root(fixture), 'button', HTMLButtonElement);
    expect(button.getAttribute('aria-label')).toBe('Theme: System');
    expect(button.textContent).toContain('System');

    button.click();
    await fixture.whenStable();
    expect(themes.current()).toBe('light');

    button.click();
    await fixture.whenStable();
    expect(themes.current()).toBe('dark');
  });

  it('hides the label in the compact form but keeps the accessible name', async () => {
    const fixture = await render(true);

    const button = requireElement(root(fixture), 'button', HTMLButtonElement);
    expect(button.getAttribute('aria-label')).toBe('Theme: System');
    expect(requireElement(root(fixture), 'span.visually-hidden', HTMLElement).textContent).toBe(
      'System',
    );
  });
});
