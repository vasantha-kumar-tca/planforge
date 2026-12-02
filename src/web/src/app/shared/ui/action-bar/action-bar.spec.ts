import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { ActionBar } from './action-bar';

@Component({
  imports: [ActionBar],
  template: `
    <rm-action-bar label="Blueprint actions">
      <button type="button">Back</button>
      <button type="button">Approve blueprint</button>
    </rm-action-bar>
  `,
})
class Host {}

describe('ActionBar', () => {
  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('projects its actions in order', async () => {
    const labels = Array.from((await render()).querySelectorAll('rm-action-bar button')).map(
      (button) => button.textContent,
    );

    expect(labels).toEqual(['Back', 'Approve blueprint']);
  });

  it('is a footer named for the view', async () => {
    const footer = requireElement(await render(), 'rm-action-bar footer', HTMLElement);

    expect(footer.getAttribute('aria-label')).toBe('Blueprint actions');
  });
});
