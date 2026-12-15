import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { StepNav, type StepNavItem } from './step-nav';

@Component({ template: '' })
class Empty {}

@Component({
  imports: [StepNav],
  template: `<rm-step-nav label="Project steps" [items]="items" />`,
})
class Host {
  items: readonly StepNavItem[] = [
    { label: 'Requirements', link: '/projects/1/documents', state: 'done' },
    {
      label: 'Blueprint',
      link: '/projects/1/blueprint',
      state: 'open',
      note: { text: 'Needs review', icon: 'warning' },
    },
    {
      label: 'Plan',
      link: '/projects/1/plan',
      state: 'locked',
    },
  ];
}

describe('StepNav', () => {
  async function render(url: string): Promise<HTMLElement> {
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
    const fixture: ComponentFixture<Host> = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('is a labelled navigation with one numbered list item per step', async () => {
    const element = await render('/projects/1/blueprint');

    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Project steps');
    expect(element.querySelectorAll('ol > li')).toHaveLength(3);
  });

  it('makes open and done steps links and a locked step plain text', async () => {
    const element = await render('/projects/1/blueprint');

    const links = Array.from(element.querySelectorAll('a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/projects/1/documents',
      '/projects/1/blueprint',
    ]);
    const locked = element.querySelector('li.locked');
    expect(locked?.querySelector('a')).toBeNull();
    expect(locked?.querySelector('[tabindex]')).toBeNull();
  });

  it('marks only the current step with aria-current="step"', async () => {
    const element = await render('/projects/1/blueprint');

    const links = Array.from(element.querySelectorAll('a'));
    expect(links.map((link) => link.getAttribute('aria-current'))).toEqual([null, 'step']);
    expect(links[1]?.classList.contains('current')).toBe(true);
  });

  it('shows a check and "done" for a done step and a number for an open one', async () => {
    const element = await render('/projects/1/documents');

    const [done, open] = Array.from(element.querySelectorAll('a'));
    expect(done.querySelector('rm-icon')).not.toBeNull();
    expect(done.textContent).toContain(', done');
    expect(open.querySelector('.marker')?.textContent.trim()).toBe('2');
  });

  it('shows only a lock and the name for a locked step, and says it is locked', async () => {
    const element = await render('/projects/1/documents');

    const locked = element.querySelector('li.locked');
    expect(locked?.querySelector('.marker rm-icon')).not.toBeNull();
    expect(locked?.querySelector('.name')?.textContent).toBe('Plan');
    expect(locked?.querySelector('.reason')).toBeNull();
    expect(locked?.textContent).not.toContain('Unlocks');
    expect(locked?.querySelector('.visually-hidden')?.textContent).toBe(', locked');
  });

  it('keeps a warning icon on a phone and lets a plain note collapse', async () => {
    const element = await render('/projects/1/documents');

    const note = element.querySelector('.note');
    expect(note?.querySelector('rm-icon')).not.toBeNull();
    expect(note?.classList.contains('collapses')).toBe(false);
    expect(note?.querySelector('.note-text')?.textContent).toBe('Needs review');
  });
});
