import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ErrorState } from './error-state';

describe('ErrorState', () => {
  let fixture: ComponentFixture<ErrorState>;
  let retries: number;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(async () => {
    retries = 0;
    fixture = TestBed.createComponent(ErrorState);
    fixture.componentRef.setInput('heading', 'The resource pool could not be loaded');
    fixture.componentRef.setInput('message', 'Check your connection, then try again.');
    fixture.componentInstance.retry.subscribe(() => {
      retries += 1;
    });
    await fixture.whenStable();
  });

  it('is an alert, so its appearance is announced', () => {
    expect(root().querySelector('.panel')?.getAttribute('role')).toBe('alert');
  });

  it('says what failed and what to check', () => {
    expect(root().querySelector('h2')?.textContent).toBe('The resource pool could not be loaded');
    expect(root().querySelector('.message')?.textContent).toBe(
      'Check your connection, then try again.',
    );
  });

  it('marks its icon as decorative', () => {
    expect(root().querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('offers "Try again" by default and emits retry when it is activated', () => {
    const button = root().querySelector('button');

    button?.click();

    expect(button?.textContent.trim()).toBe('Try again');
    expect(retries).toBe(1);
  });

  it('uses a custom retry label when given', async () => {
    fixture.componentRef.setInput('retryLabel', 'Reload');
    await fixture.whenStable();

    expect(root().querySelector('button')?.textContent.trim()).toBe('Reload');
  });

  it('renders an h2 by default', () => {
    expect(root().querySelectorAll('h2, h3, h4')).toHaveLength(1);
    expect(root().querySelector('h2')).not.toBeNull();
  });

  it.each([3, 4] as const)('renders the heading as an h%i when asked', async (level) => {
    fixture.componentRef.setInput('headingLevel', level);
    await fixture.whenStable();

    expect(root().querySelectorAll('h2, h3, h4')).toHaveLength(1);
    expect(root().querySelector(`h${String(level)}`)?.textContent).toBe(
      'The resource pool could not be loaded',
    );
  });

  it.each([2, 3, 4] as const)('takes focus on its h%i heading when asked', async (level) => {
    document.body.append(root());
    fixture.componentRef.setInput('headingLevel', level);
    await fixture.whenStable();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(root().querySelector(`h${String(level)}`));
    root().remove();
  });
});
