import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { EmptyState } from './empty-state';

@Component({
  imports: [EmptyState],
  template: `
    <rm-empty-state heading="No team members yet" message="Add the first person to the pool.">
      <button type="button" (click)="clicks = clicks + 1">Add team member</button>
    </rm-empty-state>
  `,
})
class Host {
  clicks = 0;
}

describe('EmptyState', () => {
  let fixture: ComponentFixture<Host>;

  async function render(): Promise<HTMLElement> {
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows a heading and a message', async () => {
    const element = await render();

    expect(element.querySelector('h2')?.textContent).toBe('No team members yet');
    expect(element.querySelector('.message')?.textContent).toBe(
      'Add the first person to the pool.',
    );
  });

  it('renders an h2 by default', async () => {
    const element = await render();

    expect(element.querySelectorAll('h2, h3, h4')).toHaveLength(1);
    expect(element.querySelector('h2')).not.toBeNull();
  });

  it.each([3, 4] as const)('renders the heading as an h%i when asked', async (level) => {
    const own = TestBed.createComponent(EmptyState);
    own.componentRef.setInput('heading', 'No skills yet');
    own.componentRef.setInput('message', 'Nothing here.');
    own.componentRef.setInput('headingLevel', level);
    await own.whenStable();
    const element = own.nativeElement as HTMLElement;

    expect(element.querySelectorAll('h2, h3, h4')).toHaveLength(1);
    expect(element.querySelector(`h${String(level)}`)?.textContent).toBe('No skills yet');
  });

  it('shows the projected primary action', async () => {
    const element = await render();

    expect(element.querySelector('.action button')?.textContent).toBe('Add team member');
  });

  it('lets the projected action work', async () => {
    const element = await render();

    element.querySelector('button')?.click();

    expect(fixture.componentInstance.clicks).toBe(1);
  });

  it('is static content, not a live region', async () => {
    const element = await render();

    expect(element.querySelector('[role], [aria-live]')).toBeNull();
  });
});
