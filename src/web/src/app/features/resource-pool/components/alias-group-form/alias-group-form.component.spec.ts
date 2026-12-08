import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { openOptionList, optionLabels } from '../../../../shared/ui/testing/option-list.testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type FieldErrors } from '../../data-access/models/field-errors.model';
import { type SkillAliasGroup, type SkillAliasGroupRequest } from '../../models/skill-alias.model';
import { AliasGroupFormComponent, type AliasGroupFormMode } from './alias-group-form.component';

const suggestion: SkillAliasGroup = {
  id: 'g-1',
  canonicalName: '.NET',
  aliases: ['C#', 'ASP.NET Core'],
  status: 'Suggested',
};
const confirmed: SkillAliasGroup = { ...suggestion, id: 'g-2', status: 'Confirmed' };

@Component({
  imports: [AliasGroupFormComponent],
  template: `
    <rm-alias-group-form
      [mode]="mode()"
      [group]="group()"
      [poolSkillNames]="poolSkillNames()"
      [fieldErrors]="fieldErrors()"
      [formError]="formError()"
      [groupGone]="groupGone()"
      [saving]="saving()"
      (submitted)="submissions.set([...submissions(), $event])"
      (cancelled)="cancellations.set(cancellations() + 1)"
      (fieldEdited)="edited.set([...edited(), $event])"
    />
  `,
})
class Host {
  readonly mode = signal<AliasGroupFormMode>('create');
  readonly group = signal<SkillAliasGroup | null>(null);
  readonly poolSkillNames = signal<readonly string[]>([]);
  readonly fieldErrors = signal<FieldErrors>({});
  readonly formError = signal<string | null>(null);
  readonly groupGone = signal(false);
  readonly saving = signal(false);
  readonly submissions = signal<readonly SkillAliasGroupRequest[]>([]);
  readonly cancellations = signal(0);
  readonly edited = signal<readonly string[]>([]);
}

describe('AliasGroupFormComponent', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element | null | undefined): string {
    return (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function nameInput(): HTMLInputElement {
    return requireElement(root(), 'input[id$="-name"]', HTMLInputElement);
  }

  function aliasInput(row: number): HTMLInputElement {
    return requireElement(root(), `input[id$="-alias-${String(row)}"]`, HTMLInputElement);
  }

  function aliasInputs(): HTMLInputElement[] {
    return Array.from(root().querySelectorAll<HTMLInputElement>('fieldset.row input'));
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => text(candidate) === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}"`);
    }
    return found;
  }

  function removeButton(row: number): HTMLButtonElement {
    return requireElement(
      root(),
      `button[aria-label="Remove alias ${String(row)}"]`,
      HTMLButtonElement,
    );
  }

  function summaryItems(): string[] {
    return Array.from(root().querySelectorAll('rm-error-summary li')).map((item) => text(item));
  }

  function errorTexts(container: Element | null): string[] {
    return Array.from(container?.querySelectorAll('.error') ?? []).map((error) => text(error));
  }

  async function type(input: HTMLInputElement, value: string): Promise<void> {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function click(target: HTMLElement): Promise<void> {
    target.click();
    await fixture.whenStable();
  }

  async function render(setup: (host: Host) => void = () => undefined): Promise<void> {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    setup(host);
    await fixture.whenStable();
  }

  async function update(change: (host: Host) => void): Promise<void> {
    change(host);
    await fixture.whenStable();
  }

  async function save(): Promise<void> {
    const form = requireElement(root(), 'form', HTMLFormElement);
    form.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
  }

  /** Simulates a save that failed: the host goes through "saving", then shows the errors. */
  async function failSave(errors: FieldErrors, formError: string | null = null): Promise<void> {
    await update((current) => {
      current.saving.set(true);
    });
    await update((current) => {
      current.fieldErrors.set(errors);
      current.formError.set(formError);
      current.saving.set(false);
    });
  }

  describe('create mode', () => {
    beforeEach(async () => {
      await render();
    });

    it('is a modal dialog labelled by "Create alias group", with focus on Main skill name', () => {
      const dialog = requireElement(root(), 'dialog', HTMLDialogElement);
      const title = requireElement(root(), 'dialog h2', HTMLElement);

      expect(dialog.open).toBe(true);
      expect(title.textContent.trim()).toBe('Create alias group');
      expect(dialog.getAttribute('aria-labelledby')).toBe(title.id);
      expect(document.activeElement).toBe(nameInput());
    });

    it('explains that a created group counts straight away', () => {
      expect(text(root().querySelector('form p.intro'))).toBe(
        'A group you create here is confirmed at once and counts straight away.',
      );
    });

    it('starts with an empty main name and one empty alias row', () => {
      expect(nameInput().value).toBe('');
      expect(aliasInputs().map((input) => input.value)).toEqual(['']);
    });

    it('labels every field and describes the main name by its hint', () => {
      const label = root().querySelector(`label[for="${nameInput().id}"]`);

      expect(text(label)).toBe('Main skill name');
      expect(text(root().querySelector(`#${nameInput().id}-hint`))).toBe(
        'Pick a pool skill or type a new name. The skills list and planning show this name.',
      );
      expect(nameInput().getAttribute('aria-describedby')).toBe(`${nameInput().id}-hint`);
      expect(text(root().querySelector(`label[for="${aliasInput(1).id}"]`))).toBe('Skill name');
    });

    it('groups the aliases in a "Same skill as" fieldset with a legend per row', () => {
      const legends = Array.from(root().querySelectorAll('legend')).map((legend) => text(legend));

      expect(legends).toEqual(['Same skill as', 'Alias 1']);
      expect(text(root().querySelector('.group > .hint'))).toBe(
        'Skill names that mean the same as the main name.',
      );
    });

    it('turns off spell checking on the fields and offers the pool skill names as suggestions', async () => {
      await update((current) => {
        current.poolSkillNames.set(['.NET', 'C#']);
      });

      for (const input of [nameInput(), aliasInput(1)]) {
        expect(input.getAttribute('autocomplete')).toBe('off');
        expect(input.getAttribute('spellcheck')).toBe('false');
        expect(input.getAttribute('role')).toBe('combobox');
      }
      const field = requireElement(root(), 'rm-combobox-field', HTMLElement);
      await openOptionList(field);
      expect(optionLabels(field)).toEqual(['.NET', 'C#']);
    });

    it('keeps a name that matches no pool skill', async () => {
      await update((current) => {
        current.poolSkillNames.set(['.NET', 'C#']);
      });

      await type(nameInput(), 'Rust');

      expect(text(root().querySelector('.empty'))).toBe(
        'No pool skill matches. Your name is kept.',
      );
    });

    it('offers Cancel and "Create group" in the footer', () => {
      expect(button('Cancel')).toBeTruthy();
      expect(button('Create group').getAttribute('type')).toBe('submit');
    });

    it('sends the name and every row as typed, including empty and untrimmed ones', async () => {
      await type(nameInput(), ' .NET ');
      await type(aliasInput(1), ' c# ');
      await click(button('Add alias'));
      await type(aliasInput(2), '');
      await click(button('Add alias'));
      await type(aliasInput(3), 'C#');

      await save();

      expect(host.submissions()).toEqual([
        { canonicalName: ' .NET ', aliases: [' c# ', '', 'C#'] },
      ]);
    });

    it('makes no check of its own: it sends an empty draft and leaves the verdict to the API', async () => {
      await save();

      expect(host.submissions()).toEqual([{ canonicalName: '', aliases: [''] }]);
    });

    it('contains no alias limit in its text', () => {
      expect(root().textContent).not.toMatch(/\b20\b/);
    });
  });

  describe('adding and removing aliases', () => {
    beforeEach(async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(suggestion);
      });
    });

    it('adds an empty row at the end and focuses its Skill name', async () => {
      await click(button('Add alias'));

      expect(aliasInputs().map((input) => input.value)).toEqual(['C#', 'ASP.NET Core', '']);
      expect(document.activeElement).toBe(aliasInput(3));
    });

    it('removes a row, renumbers the rest and focuses the Skill name now in that position', async () => {
      await click(removeButton(1));

      expect(aliasInputs().map((input) => input.value)).toEqual(['ASP.NET Core']);
      expect(Array.from(root().querySelectorAll('legend')).map((l) => text(l))).toEqual([
        'Same skill as',
        'Alias 1',
      ]);
      expect(document.activeElement).toBe(aliasInput(1));
    });

    it('focuses the new last row when the last row is removed', async () => {
      await click(removeButton(2));

      expect(document.activeElement).toBe(aliasInput(1));
    });

    it('focuses Add alias when no row is left', async () => {
      await click(removeButton(2));
      await click(removeButton(1));

      expect(aliasInputs()).toHaveLength(0);
      expect(document.activeElement).toBe(button('Add alias'));
    });

    it('names each Remove button after its row, starting with its visible text', () => {
      expect(text(removeButton(2))).toBe('Remove');
      expect(removeButton(2).getAttribute('aria-label')).toBe('Remove alias 2');
    });

    it('asks to drop the row errors the API sent when a row is removed', async () => {
      await update((current) => {
        current.fieldErrors.set({ 'aliases[1]': ['Duplicate.'], canonicalName: ['Bad.'] });
      });

      await click(removeButton(1));

      expect(host.edited()).toEqual(['aliases[1]']);
    });
  });

  describe('edit mode', () => {
    it('starts with the suggestion values and says saving keeps it a suggestion', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(suggestion);
      });

      expect(text(root().querySelector('dialog h2'))).toBe('Edit suggestion .NET');
      expect(text(root().querySelector('form p.intro'))).toBe(
        'Saving keeps it as a suggestion. Confirm it afterwards to make it count.',
      );
      expect(nameInput().value).toBe('.NET');
      expect(aliasInputs().map((input) => input.value)).toEqual(['C#', 'ASP.NET Core']);
      expect(button('Save')).toBeTruthy();
    });

    it('titles and explains the edit of a confirmed group', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(confirmed);
      });

      expect(text(root().querySelector('dialog h2'))).toBe('Edit alias group .NET');
      expect(text(root().querySelector('form p.intro'))).toBe('Changes count straight away.');
    });

    it('sends the edited values with Save', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(suggestion);
      });
      await type(nameInput(), 'Dotnet');

      await save();

      expect(host.submissions()).toEqual([
        { canonicalName: 'Dotnet', aliases: ['C#', 'ASP.NET Core'] },
      ]);
    });

    it('keeps the title of the name it opened with while the user types', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(suggestion);
      });

      await type(nameInput(), 'Dotnet');

      expect(text(root().querySelector('dialog h2'))).toBe('Edit suggestion .NET');
    });
  });

  describe('API errors', () => {
    beforeEach(async () => {
      await render();
    });

    it('shows canonicalName, aliases and aliases[i] under their fields, with aria-invalid and a description', async () => {
      await failSave({
        canonicalName: ['Enter a name.'],
        aliases: ['Too many aliases.'],
        'aliases[0]': ['Enter a skill name.'],
      });

      const nameField = nameInput().closest('rm-combobox-field');
      const rowField = aliasInput(1).closest('rm-combobox-field');

      expect(errorTexts(nameField)).toEqual(['Error: Enter a name.']);
      expect(errorTexts(rowField)).toEqual(['Error: Enter a skill name.']);
      expect(text(root().querySelector('.group > .errors'))).toBe('Error: Too many aliases.');
      expect(nameInput().getAttribute('aria-invalid')).toBe('true');
      expect(aliasInput(1).getAttribute('aria-invalid')).toBe('true');
      expect(nameInput().getAttribute('aria-describedby')).toBe(
        `${nameInput().id}-hint ${nameInput().id}-error`,
      );
      expect(root().querySelector('fieldset.group')?.getAttribute('aria-describedby')).toContain(
        '-aliases-error',
      );
    });

    it('lists the summary in order, naming the row as "Alias n: ..."', async () => {
      await click(button('Add alias'));
      await failSave({
        'aliases[1]': ['Duplicate.'],
        canonicalName: ['Enter a name.'],
        aliases: ['Too many aliases.'],
        'aliases[0]': ['Enter a skill name.'],
        other: ['Something else.'],
      });

      expect(root().querySelector('rm-error-summary h2')?.textContent).toBe(
        'The alias group was not saved',
      );
      expect(summaryItems()).toEqual([
        'Enter a name.',
        'Too many aliases.',
        'Alias 1: Enter a skill name.',
        'Alias 2: Duplicate.',
        'Something else.',
      ]);
    });

    it('moves focus to the summary after a failed save', async () => {
      await failSave({ canonicalName: ['Enter a name.'] });

      expect(document.activeElement).toBe(root().querySelector('rm-error-summary .panel'));
    });

    it('shows several messages for one key on separate lines in the API order', async () => {
      await failSave({ canonicalName: ['First.', 'Second.'] });

      expect(errorTexts(nameInput().closest('rm-combobox-field'))).toEqual([
        'Error: First.',
        'Error: Second.',
      ]);
    });

    it('shows a 409 text as a plain summary item with no field, and keeps the draft', async () => {
      await type(nameInput(), '.NET');
      await type(aliasInput(1), 'C#');
      const text409 = "'C#' is already in the confirmed group '.NET'.";

      await failSave({}, text409);

      expect(summaryItems()).toEqual([text409]);
      expect(root().querySelector('rm-error-summary li button')).toBeNull();
      expect(nameInput().value).toBe('.NET');
      expect(aliasInput(1).value).toBe('C#');
    });

    it('moves focus from a summary item to its field', async () => {
      await failSave({ 'aliases[0]': ['Enter a skill name.'] });

      requireElement(root(), 'rm-error-summary li button', HTMLButtonElement).click();

      expect(document.activeElement).toBe(aliasInput(1));
    });

    it('drops a field message when the user types in it, but keeps the summary item', async () => {
      await failSave({ canonicalName: ['Enter a name.'] });
      await update((current) => {
        current.edited.set([]);
      });

      await type(nameInput(), 'x');

      expect(host.edited()).toEqual(['canonicalName']);
      expect(summaryItems()).toEqual(['Enter a name.']);
    });

    it('reports an edited alias row by its key', async () => {
      await failSave({ 'aliases[0]': ['Enter a skill name.'] });

      await type(aliasInput(1), 'C#');

      expect(host.edited()).toEqual(['aliases[0]']);
    });
  });

  describe('saving', () => {
    beforeEach(async () => {
      await render();
      await update((current) => {
        current.saving.set(true);
      });
    });

    it('shows Saving… with aria-disabled on the primary button', () => {
      const primary = requireElement(root(), 'button[type="submit"]', HTMLButtonElement);

      expect(text(primary)).toBe('Saving…');
      expect(primary.getAttribute('aria-disabled')).toBe('true');
    });

    it('ignores Save, Cancel and Escape until the answer', async () => {
      await save();
      await click(button('Cancel'));
      requireElement(root(), 'dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );
      await fixture.whenStable();

      expect(host.submissions()).toEqual([]);
      expect(host.cancellations()).toBe(0);
    });
  });

  describe('cancelling', () => {
    beforeEach(async () => {
      await render();
    });

    it('asks to close on Cancel', async () => {
      await click(button('Cancel'));

      expect(host.cancellations()).toBe(1);
    });

    it('asks to close on Escape, without a prompt', async () => {
      requireElement(root(), 'dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );
      await fixture.whenStable();

      expect(host.cancellations()).toBe(1);
    });
  });

  describe('group gone', () => {
    beforeEach(async () => {
      await render((current) => {
        current.mode.set('edit');
        current.group.set(suggestion);
      });
      await update((current) => {
        current.groupGone.set(true);
      });
    });

    it('replaces the form with the message and one Close button, focused', () => {
      expect(text(root().querySelector('dialog'))).toContain(
        'This alias group no longer exists, so your changes were not saved.',
      );
      expect(root().querySelector('form')).toBeNull();
      expect(
        Array.from(root().querySelectorAll('footer button')).map((candidate) => text(candidate)),
      ).toEqual(['Close']);
      expect(document.activeElement).toBe(button('Close'));
    });

    it('asks to close with Close', async () => {
      await click(button('Close'));

      expect(host.cancellations()).toBe(1);
    });
  });
});
