import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ConfirmDialog } from './confirm-dialog';

@Component({
  imports: [ConfirmDialog],
  template: `
    <rm-confirm-dialog
      heading="Delete Rahul Mehta?"
      message="Rahul Mehta is removed from the resource pool."
      confirmLabel="Delete"
      busyLabel="Deleting…"
      [open]="open()"
      [busy]="busy()"
      [error]="error()"
      [errorActionLabel]="errorActionLabel()"
      (errorActionRequested)="errorActions.set(errorActions() + 1)"
      (confirmed)="confirmations.set(confirmations() + 1)"
      (cancelled)="cancellations.set(cancellations() + 1)"
    />
  `,
})
class Host {
  readonly open = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly errorActionLabel = signal<string | null>(null);
  readonly errorActions = signal(0);
  readonly confirmations = signal(0);
  readonly cancellations = signal(0);
}

describe('ConfirmDialog', () => {
  let fixture: ComponentFixture<Host>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function buttons(): HTMLButtonElement[] {
    return Array.from(root().querySelectorAll('footer button'));
  }

  async function update(change: (host: Host) => void): Promise<void> {
    change(fixture.componentInstance);
    await fixture.whenStable();
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    await update((host) => {
      host.open.set(true);
    });
  });

  it('asks a question that names the thing and states the consequence', () => {
    const dialog = root().querySelector('dialog');

    expect(dialog?.open).toBe(true);
    expect(root().querySelector('h2')?.textContent).toBe('Delete Rahul Mehta?');
    expect(root().querySelector('.message')?.textContent).toBe(
      'Rahul Mehta is removed from the resource pool.',
    );
    expect(dialog?.getAttribute('aria-describedby')).toBe(root().querySelector('.message')?.id);
  });

  it('offers Cancel first and the named action last', () => {
    expect(buttons().map((button) => button.textContent.trim())).toEqual(['Cancel', 'Delete']);
  });

  it('puts initial focus on Cancel, the safe choice', () => {
    expect(document.activeElement).toBe(buttons()[0]);
  });

  it('emits confirmed when the action is activated', () => {
    buttons()[1]?.click();

    expect(fixture.componentInstance.confirmations()).toBe(1);
  });

  it('emits cancelled when Cancel is activated', () => {
    buttons()[0]?.click();

    expect(fixture.componentInstance.cancellations()).toBe(1);
  });

  it('treats Escape as Cancel', () => {
    root()
      .querySelector('dialog')
      ?.dispatchEvent(new Event('cancel', { cancelable: true }));

    expect(fixture.componentInstance.cancellations()).toBe(1);
  });

  it('shows no error message by default', () => {
    expect(root().querySelector('[role="alert"]')).toBeNull();
  });

  it('shows an error in a role="alert" element with a hidden "Error:" prefix', async () => {
    await update((host) => {
      host.error.set('The member could not be deleted. Try again.');
    });

    const alert = root().querySelector('[role="alert"]');

    expect(alert?.textContent).toBe('Error: The member could not be deleted. Try again.');
    expect(alert?.querySelector('.visually-hidden')?.textContent).toBe('Error: ');
    expect(buttons().every((button) => !button.hasAttribute('aria-disabled'))).toBe(true);
  });

  it('offers no error action unless a label is given', async () => {
    await update((host) => {
      host.error.set('Something went wrong.');
    });

    expect(root().querySelector('[data-error-action]')).toBeNull();
  });

  it('offers an error action next to the error and reports its use', async () => {
    await update((host) => {
      host.error.set('The plan changed.');
      host.errorActionLabel.set('Reload');
    });

    const action = root().querySelector<HTMLButtonElement>('[data-error-action]');
    action?.click();

    expect(action?.textContent.trim()).toBe('Reload');
    expect(fixture.componentInstance.errorActions()).toBe(1);
  });

  describe('while busy', () => {
    beforeEach(async () => {
      await update((host) => {
        host.busy.set(true);
      });
    });

    it('shows the action as busy with its busy label', () => {
      expect(buttons()[1]?.textContent.trim()).toBe('Deleting…');
      expect(buttons()[1]?.getAttribute('aria-disabled')).toBe('true');
    });

    it('ignores the action, Cancel and Escape', () => {
      buttons()[1]?.click();
      buttons()[0]?.click();
      root()
        .querySelector('dialog')
        ?.dispatchEvent(new Event('cancel', { cancelable: true }));

      expect(fixture.componentInstance.confirmations()).toBe(0);
      expect(fixture.componentInstance.cancellations()).toBe(0);
    });
  });
});

@Component({
  imports: [ConfirmDialog],
  template: `
    <rm-confirm-dialog
      [heading]="named"
      message="The upload stops."
      confirmLabel="Leave and stop uploads"
      busyLabel="Leaving…"
      cancelLabel="Stay"
      [open]="true"
    />
  `,
})
class CustomCancelHost {
  readonly named = 'Stop uploading?';
}

describe('ConfirmDialog with its own Cancel wording', () => {
  it('shows the given text on the safe choice', async () => {
    const fixture = TestBed.createComponent(CustomCancelHost);
    await fixture.whenStable();

    const buttons = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('footer button'),
    );

    expect(buttons.map((button) => button.textContent.trim())).toEqual([
      'Stay',
      'Leave and stop uploads',
    ]);
  });
});

@Component({
  imports: [ConfirmDialog],
  template: `
    <rm-confirm-dialog
      heading="Restore version 1?"
      message="Version 4 is saved with the plan of version 1."
      confirmLabel="Restore"
      busyLabel="Restoring…"
      confirmVariant="primary"
      [open]="true"
    />
  `,
})
class PrimaryHost {}

describe('ConfirmDialog confirm variant', () => {
  async function confirmButton(host: new () => unknown): Promise<HTMLButtonElement | null> {
    const fixture = TestBed.createComponent(host);
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).querySelector('footer button:last-child');
  }

  it('is a danger button by default', async () => {
    const button = await confirmButton(Host);

    expect(button?.classList.contains('danger')).toBe(true);
  });

  it('is a primary button when nothing is lost', async () => {
    const button = await confirmButton(PrimaryHost);

    expect(button?.classList.contains('primary')).toBe(true);
    expect(button?.classList.contains('danger')).toBe(false);
  });
});
