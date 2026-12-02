import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouteTabs, type RouteTab } from './route-tabs';

@Component({ template: '' })
class Empty {}

@Component({
  imports: [RouteTabs],
  template: `<rm-route-tabs label="Project sections" [tabs]="tabs" />`,
})
class Host {
  readonly tabs: readonly RouteTab[] = [
    { label: 'Documents', link: '/projects/1/documents' },
    { label: 'Blueprint', link: '/projects/1/blueprint' },
    { label: 'Plan', link: '/projects/1/plan' },
  ];
}

@Component({
  imports: [RouteTabs],
  template: `<rm-route-tabs label="Project sections" [tabs]="tabs" />`,
})
class NotedHost {
  readonly tabs: readonly RouteTab[] = [
    { label: 'Documents', link: '/projects/1/documents', note: { text: '3' } },
    {
      label: 'Blueprint',
      link: '/projects/1/blueprint',
      note: { text: 'Needs review', icon: 'warning' },
    },
    { label: 'Plan', link: '/projects/1/plan', note: { text: 'Planning…', hiddenOnPhone: true } },
  ];
}

describe('RouteTabs', () => {
  async function render(url: string): Promise<ComponentFixture<Host>> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'projects/1/documents', component: Empty },
          { path: 'projects/1/blueprint', component: Empty },
          { path: 'projects/1/plan', component: Empty },
        ]),
      ],
    });
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture;
  }

  function links(fixture: ComponentFixture<Host>): HTMLAnchorElement[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a'));
  }

  it('is a labelled navigation of real links', async () => {
    const fixture = await render('/projects/1/documents');

    const nav = (fixture.nativeElement as HTMLElement).querySelector('nav');
    expect(nav?.getAttribute('aria-label')).toBe('Project sections');
    expect(links(fixture).map((link) => link.textContent.trim())).toEqual([
      'Documents',
      'Blueprint',
      'Plan',
    ]);
    expect(links(fixture).map((link) => link.getAttribute('href'))).toEqual([
      '/projects/1/documents',
      '/projects/1/blueprint',
      '/projects/1/plan',
    ]);
  });

  it('marks only the current route with aria-current="page"', async () => {
    const fixture = await render('/projects/1/blueprint');

    expect(links(fixture).map((link) => link.getAttribute('aria-current'))).toEqual([
      null,
      'page',
      null,
    ]);
    expect(links(fixture)[1].classList.contains('current')).toBe(true);
  });

  describe('notes', () => {
    async function renderNoted(): Promise<HTMLAnchorElement[]> {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(NotedHost);
      await fixture.whenStable();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a'));
    }

    it('shows a plain note after the name and keeps it on a phone', async () => {
      const [documents] = await renderNoted();

      expect(documents.querySelector('.note-text')?.textContent).toBe('3');
      expect(documents.querySelector('.note')?.classList.contains('collapses')).toBe(false);
    });

    it('lets a note with an icon, or marked hiddenOnPhone, collapse on a phone', async () => {
      const [, blueprint, plan] = await renderNoted();

      expect(blueprint.querySelector('rm-icon')).not.toBeNull();
      expect(blueprint.querySelector('.note-text')?.textContent).toBe('Needs review');
      expect(blueprint.querySelector('.note')?.classList.contains('collapses')).toBe(true);
      expect(plan.querySelector('rm-icon')).toBeNull();
      expect(plan.querySelector('.note')?.classList.contains('collapses')).toBe(true);
    });
  });

  it('moves aria-current when the route changes', async () => {
    const fixture = await render('/projects/1/documents');

    await TestBed.inject(Router).navigateByUrl('/projects/1/plan');
    await fixture.whenStable();

    expect(links(fixture).map((link) => link.getAttribute('aria-current'))).toEqual([
      null,
      null,
      'page',
    ]);
  });
});
