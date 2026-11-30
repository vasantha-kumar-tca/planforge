import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Button, type ButtonVariant } from './button';

@Component({
  imports: [Button],
  template: `
    <form (submit)="submitted.set(submitted() + 1)">
      <button
        rmButton
        type="submit"
        [variant]="variant()"
        [busy]="busy()"
        [busyLabel]="'Saving…'"
        [unavailable]="unavailable()"
        (click)="clicks.set(clicks() + 1)"
      >
        Save
      </button>
    </form>
  `,
})
class Host {
  readonly variant = signal<ButtonVariant>('primary');
  readonly busy = signal(false);
  readonly unavailable = signal(false);
  readonly clicks = signal(0);
  readonly submitted = signal(0);
}

describe('Button', () => {
  let fixture: ComponentFixture<Host>;
  let button: HTMLButtonElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    button = requireElement(fixture.nativeElement as HTMLElement, 'button', HTMLButtonElement);
  });

  async function setBusy(busy: boolean): Promise<void> {
    fixture.componentInstance.busy.set(busy);
    await fixture.whenStable();
  }

  it('shows its content and no busy markup when idle', () => {
    expect(button.textContent.trim()).toBe('Save');
    expect(button.hasAttribute('aria-disabled')).toBe(false);
    expect(button.querySelector('.spinner')).toBeNull();
  });

  it('applies the variant as a class', async () => {
    fixture.componentInstance.variant.set('danger');
    await fixture.whenStable();

    expect(button.classList.contains('danger')).toBe(true);
    expect(button.classList.contains('primary')).toBe(false);
  });

  it('supports the quiet variant for row actions', async () => {
    fixture.componentInstance.variant.set('quiet');
    await fixture.whenStable();

    expect(button.classList.contains('quiet')).toBe(true);
  });

  it('emits click when idle', () => {
    button.click();

    expect(fixture.componentInstance.clicks()).toBe(1);
  });

  describe('when busy', () => {
    beforeEach(async () => {
      await setBusy(true);
    });

    it('shows the busy label and a decorative spinner instead of the content', () => {
      expect(button.textContent.trim()).toBe('Saving…');
      expect(button.querySelector('.spinner')?.getAttribute('aria-hidden')).toBe('true');
    });

    it('is aria-disabled rather than disabled, so it keeps keyboard focus', () => {
      button.focus();

      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(button.disabled).toBe(false);
      expect(document.activeElement).toBe(button);
    });

    it('ignores activation: no click for the owner and no form submit', () => {
      button.click();

      expect(fixture.componentInstance.clicks()).toBe(0);
      expect(fixture.componentInstance.submitted()).toBe(0);
    });

    it('works again once it is no longer busy', async () => {
      await setBusy(false);

      button.click();

      expect(button.textContent.trim()).toBe('Save');
      expect(fixture.componentInstance.clicks()).toBe(1);
    });
  });

  describe('when unavailable', () => {
    beforeEach(async () => {
      fixture.componentInstance.unavailable.set(true);
      await fixture.whenStable();
    });

    it('is aria-disabled and still focusable, without a spinner', () => {
      button.focus();

      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(button.disabled).toBe(false);
      expect(document.activeElement).toBe(button);
      expect(button.querySelector('.spinner')).toBeNull();
      expect(button.textContent.trim()).toBe('Save');
      expect(button.classList.contains('unavailable')).toBe(true);
    });

    it('ignores activation: no click for the owner and no form submit', () => {
      button.click();

      expect(fixture.componentInstance.clicks()).toBe(0);
      expect(fixture.componentInstance.submitted()).toBe(0);
    });

    it('works again once it is available', async () => {
      fixture.componentInstance.unavailable.set(false);
      await fixture.whenStable();

      button.click();

      expect(button.hasAttribute('aria-disabled')).toBe(false);
      expect(fixture.componentInstance.clicks()).toBe(1);
    });
  });
});
