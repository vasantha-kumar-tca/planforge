import { Component } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Disclosure } from './disclosure';

@Component({
  imports: [Disclosure],
  template: `
    <rm-disclosure heading="Details" hint="two items" [level]="level" [open]="startOpen">
      <p class="content">Hello</p>
    </rm-disclosure>
  `,
})
class Host {
  level: 2 | 3 | 4 = 3;
  startOpen = false;
}

describe('Disclosure', () => {
  async function render(
    setup: (host: Host) => void = () => undefined,
  ): Promise<ComponentFixture<Host>> {
    const fixture = TestBed.createComponent(Host);
    setup(fixture.componentInstance);
    await fixture.whenStable();
    return fixture;
  }

  function rootOf(fixture: ComponentFixture<Host>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('is closed by default with the hint in the heading button and the body hidden', async () => {
    const element = rootOf(await render());

    const button = element.querySelector<HTMLButtonElement>('h3 button');
    expect(button?.textContent.replaceAll(/\s+/g, ' ').trim()).toBe('Details · two items');
    expect(button?.getAttribute('aria-expanded')).toBe('false');
    const body = element.querySelector<HTMLElement>('.body');
    expect(button?.getAttribute('aria-controls')).toBe(body?.id);
    expect(body?.hidden).toBe(true);
  });

  it('shows and hides the body each time the button is pressed', async () => {
    const fixture = await render();
    const button = rootOf(fixture).querySelector<HTMLButtonElement>('h3 button');
    const body = rootOf(fixture).querySelector<HTMLElement>('.body');

    button?.click();
    await fixture.whenStable();
    expect(button?.getAttribute('aria-expanded')).toBe('true');
    expect(body?.hidden).toBe(false);

    button?.click();
    await fixture.whenStable();
    expect(button?.getAttribute('aria-expanded')).toBe('false');
    expect(body?.hidden).toBe(true);
  });

  it('starts open when asked to and uses the requested heading level', async () => {
    const element = rootOf(
      await render((host) => {
        host.startOpen = true;
        host.level = 2;
      }),
    );

    expect(element.querySelector('h2 button')?.getAttribute('aria-expanded')).toBe('true');
    expect(element.querySelector<HTMLElement>('.body')?.hidden).toBe(false);
  });
});
