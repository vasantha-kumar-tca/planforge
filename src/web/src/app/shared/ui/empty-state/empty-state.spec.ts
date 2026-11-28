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
