import { TestBed } from '@angular/core/testing';
import { LoadingState } from './loading-state';

describe('LoadingState', () => {
  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(LoadingState);
    fixture.componentRef.setInput('label', 'Loading the resource pool…');
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('says what is loading in text', async () => {
    const element = await render();

    expect(element.textContent.trim()).toBe('Loading the resource pool…');
  });

  it('hides the spinner from assistive technology', async () => {
    const element = await render();

    expect(element.querySelector('.spinner')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('leaves the live announcement to the page status region', async () => {
    const element = await render();

    expect(element.querySelector('[role], [aria-live]')).toBeNull();
  });
});
