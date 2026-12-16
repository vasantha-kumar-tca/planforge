import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { Dialog, type DialogSize } from './dialog';

@Component({
  imports: [Dialog],
  template: `
    <rm-dialog
      [open]="open()"
      [busy]="busy()"
      [size]="size()"
      [closeLabel]="closeLabel()"
      [focusTitleOnOpen]="focusTitle()"
      [fillBody]="fillBody()"
      heading="Add team member"
      descriptionId="intro"
      (cancelRequested)="cancelRequests.set(cancelRequests() + 1)"
    >
      <nav rmDialogAbove aria-label="Where you are">Epic E1</nav>
      <p id="intro">All fields are required.</p>
      <input id="first-field" aria-label="First field" />
      <input id="second-field" aria-label="Second field" data-initial-focus />
      <button rmDialogFooter type="button">Save</button>
    </rm-dialog>
  `,
})
class Host {
  readonly open = signal(false);
  readonly busy = signal(false);
  readonly size = signal<DialogSize>('md');
  readonly closeLabel = signal<string | null>(null);
  readonly focusTitle = signal(false);
  readonly fillBody = signal(false);
  readonly cancelRequests = signal(0);
}

@Component({
  imports: [Dialog],
  template: `
    @if (present()) {
      <rm-dialog [open]="true" heading="Removed while open">
        <input aria-label="Inside" />
      </rm-dialog>
    }
  `,
})
class RemovableHost {
  readonly present = signal(true);
}

describe('Dialog', () => {
  let fixture: ComponentFixture<Host>;
  let opener: HTMLButtonElement;

  function nativeDialog(): HTMLDialogElement {
    return requireElement(fixture.nativeElement as HTMLElement, 'dialog', HTMLDialogElement);
  }

  async function setOpen(open: boolean): Promise<void> {
    fixture.componentInstance.open.set(open);
    await fixture.whenStable();
  }

  beforeEach(async () => {
    opener = document.createElement('button');
    opener.textContent = 'Add team member';
    document.body.appendChild(opener);
    fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    opener.focus();
  });

  afterEach(() => {
    opener.remove();
  });

  it('stays closed until the owner opens it', () => {
    expect(nativeDialog().open).toBe(false);
  });

  it('opens as a modal when open becomes true, and closes when it becomes false', async () => {
    await setOpen(true);

    expect(nativeDialog().open).toBe(true);

    await setOpen(false);

    expect(nativeDialog().open).toBe(false);
  });

  it('is named by its heading and described by the projected intro text', async () => {
    await setOpen(true);

    const dialog = nativeDialog();
    const title = dialog.querySelector('h2');

    expect(title?.textContent).toBe('Add team member');
    expect(dialog.getAttribute('aria-labelledby')).toBe(title?.id);
    expect(dialog.getAttribute('aria-describedby')).toBe('intro');
  });

  it('puts the footer buttons after the body content', async () => {
    await setOpen(true);

    const footer = nativeDialog().querySelector('footer');
    const body = nativeDialog().querySelector('.body');

    expect(footer?.querySelector('button')?.textContent).toBe('Save');
    expect(body?.querySelector('#first-field')).not.toBeNull();
    expect(body?.querySelector('button')).toBeNull();
  });

  it('moves focus to the element marked data-initial-focus when it opens', async () => {
    await setOpen(true);

    expect(document.activeElement?.id).toBe('second-field');
  });

  it('returns focus to the element that had it before the dialog opened', async () => {
    await setOpen(true);

    await setOpen(false);

    expect(document.activeElement).toBe(opener);
  });

  it('does not fail when the opening element no longer exists on close', async () => {
    await setOpen(true);
    opener.remove();

    await setOpen(false);

    expect(nativeDialog().open).toBe(false);
  });

  describe('Escape (the native cancel event)', () => {
    function pressEscape(): Event {
      const event = new Event('cancel', { cancelable: true });
      nativeDialog().dispatchEvent(event);
      return event;
    }

    it('does not close the dialog itself; it asks the owner', async () => {
      await setOpen(true);

      const event = pressEscape();

      expect(event.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.cancelRequests()).toBe(1);
      expect(nativeDialog().open).toBe(true);
    });

    it('still reaches the dialog when the focused close button shows its tooltip', async () => {
      fixture.componentInstance.closeLabel.set('Close details');
      await setOpen(true);
      const close = requireElement(nativeDialog(), 'header button', HTMLButtonElement);
      close.dispatchEvent(new FocusEvent('focus'));
      await fixture.whenStable();
      const keydown = new KeyboardEvent('keydown', {
        key: 'Escape',
        keyCode: 27,
        bubbles: true,
        cancelable: true,
      });

      close.dispatchEvent(keydown);
      const cancel = pressEscape();

      expect(keydown.defaultPrevented).toBe(false);
      expect(cancel.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.cancelRequests()).toBe(1);
    });

    it('is ignored while the owner reports busy', async () => {
      await setOpen(true);
      fixture.componentInstance.busy.set(true);
      await fixture.whenStable();

      const event = pressEscape();

      expect(event.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.cancelRequests()).toBe(0);
    });
  });

  it('uses the small layout for a confirm-sized dialog', async () => {
    fixture.componentInstance.size.set('sm');
    await fixture.whenStable();

    expect(nativeDialog().classList.contains('small')).toBe(true);
  });

  it('lets the body scroll by default', async () => {
    await fixture.whenStable();

    expect(nativeDialog().querySelector('.body')?.classList.contains('fill')).toBe(false);
  });

  it('hands the body height to the content when fillBody is set', async () => {
    fixture.componentInstance.fillBody.set(true);
    await fixture.whenStable();

    expect(nativeDialog().querySelector('.body')?.classList.contains('fill')).toBe(true);
  });

  it('uses the large layout for a details dialog', async () => {
    fixture.componentInstance.size.set('lg');
    await fixture.whenStable();

    expect(nativeDialog().classList.contains('large')).toBe(true);
  });

  describe('header close button', () => {
    function closeButton(): HTMLButtonElement | null {
      return nativeDialog().querySelector<HTMLButtonElement>('header button');
    }

    it('is absent unless the owner names it', async () => {
      await setOpen(true);

      expect(closeButton()).toBeNull();
    });

    it('asks the owner to close, like Escape, and shows the line above the title', async () => {
      fixture.componentInstance.closeLabel.set('Close details');
      await setOpen(true);

      closeButton()?.click();

      expect(closeButton()?.getAttribute('aria-label')).toBe('Close details');
      expect(nativeDialog().querySelector('header nav')?.textContent).toBe('Epic E1');
      expect(fixture.componentInstance.cancelRequests()).toBe(1);
    });

    it('is ignored while the owner reports busy', async () => {
      fixture.componentInstance.closeLabel.set('Close details');
      await setOpen(true);
      fixture.componentInstance.busy.set(true);
      await fixture.whenStable();

      closeButton()?.click();

      expect(fixture.componentInstance.cancelRequests()).toBe(0);
    });
  });

  it('can put focus on the title when it opens', async () => {
    fixture.componentInstance.focusTitle.set(true);
    await setOpen(true);

    expect(document.activeElement).toBe(nativeDialog().querySelector('h2'));
  });

  it('moves focus to the first element inside it that matches a selector', async () => {
    await setOpen(true);
    const dialog = fixture.debugElement.children[0].componentInstance as Dialog;

    dialog.focusIn('#first-field');

    expect(document.activeElement?.id).toBe('first-field');
  });

  it('closes and returns focus to its opener when the owner removes it while open', async () => {
    const removable = TestBed.createComponent(RemovableHost);
    document.body.append(removable.nativeElement as HTMLElement);
    await removable.whenStable();
    const inside = requireElement(
      removable.nativeElement as HTMLElement,
      'dialog',
      HTMLDialogElement,
    );
    expect(inside.open).toBe(true);

    removable.componentInstance.present.set(false);
    await removable.whenStable();

    expect(inside.open).toBe(false);
    expect(document.activeElement).toBe(opener);
    (removable.nativeElement as HTMLElement).remove();
  });
});
