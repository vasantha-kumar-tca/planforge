import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { requireElement } from '../../../shared/ui/testing/dom.testing';
import { SidebarNav, type SidebarVariant } from './sidebar-nav';

describe('SidebarNav', () => {
  let fixture: ComponentFixture<SidebarNav>;
  let root: HTMLElement;

  async function render(
    variant: SidebarVariant,
    collapsible = false,
    url = '/projects',
  ): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'projects', children: [] },
          { path: 'resource-pool', children: [] },
          { path: 'skills', children: [] },
          { path: 'settings', children: [] },
        ]),
      ],
    });
    fixture = TestBed.createComponent(SidebarNav);
    fixture.componentRef.setInput('variant', variant);
    fixture.componentRef.setInput('collapsible', collapsible);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('labels the navigation "Main" and lists Projects, Resource pool, Skills and Settings', async () => {
    await render('full');

    const links = Array.from(root.querySelectorAll('nav a'));

    expect(root.querySelector('nav')?.getAttribute('aria-label')).toBe('Main');
    expect(links.map((link) => link.textContent.trim())).toEqual([
      'Projects',
      'Resource pool',
      'Skills',
      'Settings',
    ]);
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/projects',
      '/resource-pool',
      '/skills',
      '/settings',
    ]);
  });

  it('marks only the link of the current route with aria-current="page"', async () => {
    await render('full', false, '/skills');

    const current = Array.from(root.querySelectorAll('nav a[aria-current="page"]'));

    expect(current.map((link) => link.textContent.trim())).toEqual(['Skills']);
  });

  it('keeps the full link names in the rail and shows a short label to sight only', async () => {
    await render('rail');

    const pool = requireElement(root, 'nav li:nth-child(2) a', HTMLAnchorElement);

    expect(pool.querySelector('.visually-hidden')?.textContent.trim()).toBe('Resource pool');
    expect(pool.querySelector('.short')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('has no collapse or close button unless asked', async () => {
    await render('full');

    expect(root.querySelector('button.collapse')).toBeNull();
    expect(root.querySelector('button[aria-label="Close menu"]')).toBeNull();
  });

  it('offers a collapse button that reports whether the sidebar is expanded', async () => {
    await render('full', true);
    const toggled = vi.fn();
    fixture.componentInstance.collapseToggled.subscribe(toggled);
    const button = requireElement(root, 'button.collapse', HTMLButtonElement);

    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(button.textContent).toContain('Collapse sidebar');
    button.click();

    expect(toggled).toHaveBeenCalledOnce();
  });

  it('names the collapse button "Expand sidebar" in the rail', async () => {
    await render('rail', true);

    const button = requireElement(root, 'button.collapse', HTMLButtonElement);

    expect(button.getAttribute('aria-expanded')).toBe('false');
    expect(button.textContent).toContain('Expand sidebar');
  });

  it('has a Close menu button in the drawer that asks to close', async () => {
    await render('drawer');
    const closed = vi.fn();
    fixture.componentInstance.closeRequested.subscribe(closed);

    requireElement(root, 'button[aria-label="Close menu"]', HTMLButtonElement).click();

    expect(closed).toHaveBeenCalledOnce();
  });

  it('reports a chosen destination', async () => {
    await render('drawer');
    const navigated = vi.fn();
    fixture.componentInstance.navigated.subscribe(navigated);

    requireElement(root, 'nav a', HTMLAnchorElement).click();

    expect(navigated).toHaveBeenCalledOnce();
  });
});
