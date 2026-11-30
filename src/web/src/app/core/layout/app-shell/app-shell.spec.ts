import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AppShell } from './app-shell';

@Component({ template: '<h1>{{ title }}</h1>' })
class StubPage {
  protected readonly title = 'Resource pool';
}

describe('AppShell', () => {
  async function render(url = '/resource-pool'): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'resource-pool', component: StubPage },
          { path: 'skills', component: StubPage },
        ]),
      ],
    });
    const fixture = TestBed.createComponent(AppShell);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the product name as plain text, not a heading', async () => {
    const element = await render();

    expect(element.querySelector('.product-name')?.textContent).toBe('ReqMapper');
    expect(element.querySelector('header h1')).toBeNull();
  });

  it('offers the skip link as the first focusable element', async () => {
    const element = await render();

    const first = element.querySelector('a, button');

    expect(first?.textContent).toContain('Skip to main content');
  });

  it('moves focus to the main landmark when the skip link is activated', async () => {
    const element = await render();
    const main = element.querySelector<HTMLElement>('main#main-content');

    element.querySelector<HTMLAnchorElement>('.skip-link')?.click();

    expect(main?.getAttribute('tabindex')).toBe('-1');
    expect(document.activeElement).toBe(main);
  });

  it('labels the navigation "Main" and links to the resource pool', async () => {
    const element = await render();

    const nav = element.querySelector('nav');
    const link = nav?.querySelector('a');

    expect(nav?.getAttribute('aria-label')).toBe('Main');
    expect(link?.textContent.trim()).toBe('Resource pool');
    expect(link?.getAttribute('href')).toBe('/resource-pool');
  });

  it('links to projects last', async () => {
    const element = await render();

    const links = Array.from(element.querySelectorAll('nav a'));

    expect(links[2]?.textContent.trim()).toBe('Projects');
    expect(links[2]?.getAttribute('href')).toBe('/projects');
  });

  it('lists Resource pool, Skills and Projects in that order', async () => {
    const element = await render();

    const links = Array.from(element.querySelectorAll('nav a'));

    expect(links.map((link) => link.textContent.trim())).toEqual([
      'Resource pool',
      'Skills',
      'Projects',
    ]);
    expect(links[1]?.getAttribute('href')).toBe('/skills');
  });

  it('marks only Skills as current on /skills', async () => {
    const element = await render('/skills');

    const current = Array.from(element.querySelectorAll('nav a[aria-current="page"]'));

    expect(current.map((link) => link.textContent.trim())).toEqual(['Skills']);
  });

  it('marks the link of the current route with aria-current="page"', async () => {
    const element = await render('/resource-pool');

    expect(element.querySelector('nav a')?.getAttribute('aria-current')).toBe('page');
  });

  it('renders the routed page inside main', async () => {
    const element = await render();

    expect(element.querySelector('main h1')?.textContent).toBe('Resource pool');
  });
});
