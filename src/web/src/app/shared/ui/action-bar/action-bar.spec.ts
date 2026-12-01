import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActionBar } from './action-bar';

@Component({
  imports: [ActionBar],
  template: `
    <rm-action-bar>
      <button type="button">Back</button>
      <button type="button">Approve blueprint</button>
    </rm-action-bar>
  `,
})
class Host {}

describe('ActionBar', () => {
  it('projects its actions in order', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    const labels = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('rm-action-bar button'),
    ).map((button) => button.textContent);

    expect(labels).toEqual(['Back', 'Approve blueprint']);
  });
});
