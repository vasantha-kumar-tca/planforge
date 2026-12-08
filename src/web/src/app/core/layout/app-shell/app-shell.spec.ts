import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { requireElement } from '../../../shared/ui/testing/dom.testing';
import { setViewport } from '../../../shared/ui/testing/viewport.testing';
import { ToastService } from '../../toast/toast.service';
import { AppShell } from './app-shell';

@Component({ template: '<h1>{{ title }}</h1>' })
class StubPage {
  protected readonly title = 'Projects';
}

describe('AppShell', () => {
  let fixture: ComponentFixture<AppShell>;
  let root: HTMLElement;

  async function render(
    viewport: Parameters<typeof setViewport>[0],
    url = '/projects',
  ): Promise<void> {
    setViewport(viewport);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'projects', component: StubPage },
          { path: 'resource-pool', component: StubPage },
          { path: 'skills', component: StubPage },
          { path: 'settings', component: StubPage },
        ]),
      ],
    });
    fixture = TestBed.createComponent(AppShell);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
  }

  afterEach(() => {
    setViewport('narrow');
    document.body.replaceChildren();
  });

  it('offers the skip link as the first focusable element', async () => {
    await render('desktop');

    expect(root.querySelector('a, button')?.textContent).toContain('Skip to main content');
  });

  it('moves focus to the main landmark when the skip link is activated', async () => {
    await render('desktop');
    const main = requireElement(root, 'main#main-content', HTMLElement);

    requireElement(root, '.skip-link', HTMLAnchorElement).click();

    expect(main.getAttribute('tabindex')).toBe('-1');
    expect(document.activeElement).toBe(main);
  });

  it('renders the routed page inside main, with no heading of its own in the frame', async () => {
    await render('desktop');

    expect(root.querySelector('main h1')?.textContent).toBe('Projects');
    expect(root.querySelectorAll('h1')).toHaveLength(1);
  });

  describe('the toast host', () => {
    it('sits after main, so Tab from the end of a page reaches the toast', async () => {
      await render('desktop');

      const main = requireElement(root, 'main', HTMLElement);
      const host = requireElement(root, 'rm-toast-host', HTMLElement);

      expect(main.compareDocumentPosition(host) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });

    it('is out of the grid flow, so main and the sidebar keep their own cells', async () => {
      await render('desktop');

      const host = requireElement(root, 'rm-toast-host', HTMLElement);

      expect(getComputedStyle(host).position).toBe('fixed');
      expect(getComputedStyle(requireElement(root, 'main', HTMLElement)).position).not.toBe(
        'fixed',
      );
    });

    it('shows the toast the service is given, outside main', async () => {
      await render('desktop');

      TestBed.inject(ToastService).show('Project saved.');
      await fixture.whenStable();

      const host = requireElement(root, 'rm-toast-host', HTMLElement);
      expect(host.textContent).toContain('Project saved.');
      expect(requireElement(root, 'main', HTMLElement).contains(host)).toBe(false);
    });
  });

  describe('from 1024px', () => {
    it('shows a full sidebar landmark with the navigation and the current page marked', async () => {
      await render('desktop', '/resource-pool');

      const sidebar = root.querySelector('aside');
      const current = sidebar?.querySelector('a[aria-current="page"]');

      expect(sidebar?.getAttribute('aria-label')).toBe('Sidebar');
      expect(current?.textContent.trim()).toBe('Resource pool');
      expect(root.querySelector('.menu-button')).toBeNull();
    });

    it('collapses to a rail and expands again', async () => {
      await render('desktop');
      const toggle = requireElement(root, 'button.collapse', HTMLButtonElement);

      toggle.click();
      await fixture.whenStable();
      expect(root.classList.contains('rail')).toBe(true);
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(toggle.getAttribute('title')).toBe('Expand sidebar');
      expect(toggle.getAttribute('aria-controls')).toBe(
        requireElement(root, 'aside', HTMLElement).id,
      );

      toggle.click();
      await fixture.whenStable();
      expect(root.classList.contains('rail')).toBe(false);
      expect(toggle.getAttribute('aria-expanded')).toBe('true');
    });
  });

  describe('from 600 to 1023px', () => {
    it('shows the rail with no collapse button, keeping accessible link names', async () => {
      await render('medium');

      const names = Array.from(root.querySelectorAll('aside nav a')).map((link) =>
        link.textContent.replace(/\s+/g, ' ').trim(),
      );

      expect(root.classList.contains('rail')).toBe(true);
      expect(root.querySelector('button.collapse')).toBeNull();
      expect(names[0]).toContain('Projects');
    });
  });

  describe('below 600px', () => {
    it('shows a top bar with a Menu button that is collapsed at first', async () => {
      await render('narrow');

      const menu = requireElement(root, '.menu-button', HTMLButtonElement);

      expect(root.querySelector('aside')).toBeNull();
      expect(menu.textContent).toContain('Menu');
      expect(menu.getAttribute('aria-expanded')).toBe('false');
    });

    it('opens the drawer on Menu and puts focus on the first link', async () => {
      await render('narrow');
      const menu = requireElement(root, '.menu-button', HTMLButtonElement);

      menu.click();
      await fixture.whenStable();

      const dialog = requireElement(root, 'dialog', HTMLDialogElement);
      expect(dialog.getAttribute('aria-label')).toBe('Menu');
      expect(menu.getAttribute('aria-expanded')).toBe('true');
      expect(document.activeElement?.textContent.trim()).toBe('Projects');
    });

    it('returns focus to Menu when the drawer is closed', async () => {
      await render('narrow');
      const menu = requireElement(root, '.menu-button', HTMLButtonElement);
      menu.click();
      await fixture.whenStable();

      requireElement(root, 'button[aria-label="Close menu"]', HTMLButtonElement).click();
      await fixture.whenStable();

      expect(requireElement(root, 'dialog', HTMLDialogElement).open).toBe(false);
      expect(document.activeElement).toBe(menu);
      expect(menu.getAttribute('aria-expanded')).toBe('false');
    });

    it('closes on Escape and returns focus to Menu', async () => {
      await render('narrow');
      const menu = requireElement(root, '.menu-button', HTMLButtonElement);
      menu.click();
      await fixture.whenStable();

      requireElement(root, 'dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );
      await fixture.whenStable();

      expect(requireElement(root, 'dialog', HTMLDialogElement).open).toBe(false);
      expect(document.activeElement).toBe(menu);
      expect(menu.getAttribute('aria-expanded')).toBe('false');
    });

    it('closes when the scrim is clicked and returns focus to Menu', async () => {
      await render('narrow');
      const menu = requireElement(root, '.menu-button', HTMLButtonElement);
      menu.click();
      await fixture.whenStable();
      const dialog = requireElement(root, 'dialog', HTMLDialogElement);

      // The scrim is the dialog element itself, so the click targets it, not its content.
      dialog.click();
      await fixture.whenStable();

      expect(dialog.open).toBe(false);
      expect(document.activeElement).toBe(menu);
      expect(menu.getAttribute('aria-expanded')).toBe('false');
    });

    it('keeps the drawer open when its content is clicked', async () => {
      await render('narrow');
      requireElement(root, '.menu-button', HTMLButtonElement).click();
      await fixture.whenStable();

      requireElement(root, 'dialog nav', HTMLElement).click();
      await fixture.whenStable();

      expect(requireElement(root, 'dialog', HTMLDialogElement).open).toBe(true);
    });

    it('does not report an open menu after the window was widened and narrowed again', async () => {
      await render('narrow');
      requireElement(root, '.menu-button', HTMLButtonElement).click();
      await fixture.whenStable();

      setViewport('medium');
      await fixture.whenStable();
      setViewport('narrow');
      await fixture.whenStable();

      const menu = requireElement(root, '.menu-button', HTMLButtonElement);
      expect(menu.getAttribute('aria-expanded')).toBe('false');
    });

    it('moves focus to main after a destination is chosen', async () => {
      await render('narrow');
      requireElement(root, '.menu-button', HTMLButtonElement).click();
      await fixture.whenStable();

      const skills = Array.from(root.querySelectorAll<HTMLAnchorElement>('dialog a')).find(
        (link) => link.textContent.trim() === 'Skills',
      );
      skills?.click();
      await fixture.whenStable();

      expect(document.activeElement).toBe(requireElement(root, 'main', HTMLElement));
    });
  });
});
