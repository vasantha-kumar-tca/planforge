import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { TeamNameDialogComponent, type TeamNameDialogMode } from './team-name-dialog.component';

@Component({
  imports: [TeamNameDialogComponent],
  template: `
    <rm-team-name-dialog
      [mode]="mode()"
      [initialName]="initialName()"
      [maxLength]="60"
      [saving]="saving()"
      [errors]="errors()"
      [formError]="formError()"
      [teamGone]="teamGone()"
      (submitted)="submissions.set([...submissions(), $event])"
      (cancelled)="cancellations.set(cancellations() + 1)"
      (nameEdited)="edits.set(edits() + 1)"
    />
  `,
})
class Host {
  readonly mode = signal<TeamNameDialogMode>('create');
  readonly initialName = signal('');
  readonly saving = signal(false);
  readonly errors = signal<readonly string[]>([]);
  readonly formError = signal<string | null>(null);
  readonly teamGone = signal(false);
  readonly submissions = signal<readonly string[]>([]);
  readonly cancellations = signal(0);
  readonly edits = signal(0);
}

describe('TeamNameDialogComponent', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function input(): HTMLInputElement {
    return requireElement(root(), 'input', HTMLInputElement);
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}"`);
    }
    return found;
  }

  async function render(setup: (current: Host) => void = () => undefined): Promise<void> {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    setup(host);
    await fixture.whenStable();
  }

  async function type(value: string): Promise<void> {
    input().value = value;
    input().dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('is titled New team, with a hint from the limit and the cursor in the field', async () => {
    await render();

    expect(root().querySelector('h2')?.textContent).toBe('New team');
    expect(root().textContent).toContain('Up to 60 characters, unique.');
    expect(document.activeElement).toBe(input());
    expect(root().querySelector(`label[for="${input().id}"]`)?.textContent.trim()).toBe('Name');
  });

  it('sends the typed name with Create team', async () => {
    await render();
    await type('Payments');

    button('Create team').click();
    await fixture.whenStable();

    expect(host.submissions()).toEqual(['Payments']);
  });

  it('starts with the current name when renaming, and offers Save name', async () => {
    await render((current) => {
      current.mode.set('rename');
      current.initialName.set('Payments');
    });

    expect(root().querySelector('h2')?.textContent).toBe('Rename team');
    expect(input().value).toBe('Payments');
    expect(button('Save name')).toBeTruthy();
  });

  it('shows the API message under the field and tells the page when the name is edited', async () => {
    await render((current) => {
      current.errors.set(['A team named Payments already exists.']);
    });

    expect(root().querySelector('.error')?.textContent).toContain(
      'A team named Payments already exists.',
    );
    expect(input().getAttribute('aria-invalid')).toBe('true');

    await type('Pay');

    expect(host.edits()).toBe(1);
  });

  it('shows a message that is not about the name under the field too', async () => {
    await render((current) => {
      current.formError.set('Could not save the team. Try again.');
    });

    expect(root().querySelector('.error')?.textContent).toContain('Could not save the team.');
  });

  it('does not send while saving, and shows the busy label', async () => {
    await render((current) => {
      current.saving.set(true);
    });

    expect(root().textContent).toContain('Saving…');
    button('Saving…').click();
    await fixture.whenStable();

    expect(host.submissions()).toEqual([]);
  });

  it('reports Cancel', async () => {
    await render();

    button('Cancel').click();

    expect(host.cancellations()).toBe(1);
  });

  it('replaces the field with "This team no longer exists." and a focused Close', async () => {
    await render((current) => {
      current.teamGone.set(true);
    });

    expect(root().querySelector('[role="alert"]')?.textContent).toBe('This team no longer exists.');
    expect(root().querySelector('input')).toBeNull();
    expect(document.activeElement).toBe(button('Close'));

    button('Close').click();

    expect(host.cancellations()).toBe(1);
  });
});
