import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  comboboxOf,
  openOptionList,
  optionLabels,
  selectOption,
} from '../../../../shared/ui/testing/option-list.testing';
import { type Team } from '../../data-access/models/team.model';
import { type FieldErrors } from '../../data-access/models/field-errors.model';
import {
  type TeamMember,
  type UpdateTeamMemberRequest,
} from '../../data-access/models/team-member.model';
import { type TeamMemberRules } from '../../data-access/models/team-member-rules.model';
import { TeamMemberFormComponent, type TeamMemberFormMode } from './team-member-form.component';

const defaultRules: TeamMemberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 2,
  minimumProficiency: 1,
  maximumProficiency: 5,
  minimumYearsOfExperience: 0,
  maximumYearsOfExperience: 50,
  maxTeamNameLength: 60,
};

const mei: TeamMember = {
  id: 'id-mei',
  name: 'Mei Lin',
  weeklyCapacityHours: 37.5,
  yearsOfExperience: null,
  teamId: null,
  teamName: null,
  skills: [
    { name: 'Python', proficiency: 5, yearsOfExperience: null },
    { name: 'Docker', proficiency: 3, yearsOfExperience: null },
  ],
};

@Component({
  imports: [TeamMemberFormComponent],
  template: `
    <rm-team-member-form
      [mode]="mode()"
      [member]="member()"
      [rules]="rules()"
      [teams]="teams()"
      [fieldErrors]="fieldErrors()"
      [formError]="formError()"
      [memberGone]="memberGone()"
      [saving]="saving()"
      (submitted)="submissions.set([...submissions(), $event])"
      (cancelled)="cancellations.set(cancellations() + 1)"
      (fieldEdited)="edited.set([...edited(), $event])"
    />
  `,
})
class Host {
  readonly mode = signal<TeamMemberFormMode>('add');
  readonly member = signal<TeamMember | null>(null);
  readonly rules = signal(defaultRules);
  readonly teams = signal<readonly Team[]>([
    { id: 't-pay', name: 'Payments', memberCount: 2 },
    { id: 't-mob', name: 'Mobile', memberCount: 1 },
  ]);
  readonly fieldErrors = signal<FieldErrors>({});
  readonly formError = signal<string | null>(null);
  readonly memberGone = signal(false);
  readonly saving = signal(false);
  readonly submissions = signal<readonly UpdateTeamMemberRequest[]>([]);
  readonly cancellations = signal(0);
  readonly edited = signal<readonly string[]>([]);
}

describe('TeamMemberFormComponent', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function nameInput(): HTMLInputElement {
    return requireElement(root(), 'input[id$="-name"]', HTMLInputElement);
  }

  function hoursInput(): HTMLInputElement {
    return requireElement(root(), 'input[id$="-hours"]', HTMLInputElement);
  }

  function totalYearsInput(): HTMLInputElement {
    return requireElement(root(), 'input[id$="-years"]', HTMLInputElement);
  }

  function rowYearsInput(row: number): HTMLInputElement {
    return requireElement(
      root(),
      `input[id$="-skill-${String(row)}-yearsOfExperience"]`,
      HTMLInputElement,
    );
  }

  function rowNameInput(row: number): HTMLInputElement {
    return requireElement(root(), `input[id$="-skill-${String(row)}-name"]`, HTMLInputElement);
  }

  function rowProficiency(row: number): HTMLElement {
    const control = requireElement(
      root(),
      `[id$="-skill-${String(row)}-proficiency"][role="combobox"]`,
      HTMLElement,
    );
    return control.closest<HTMLElement>('rm-select-field') ?? control;
  }

  function shownProficiency(row: number): string {
    return comboboxOf(rowProficiency(row)).textContent.trim();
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

  function summaryItems(): string[] {
    return Array.from(root().querySelectorAll('rm-error-summary li')).map((item) =>
      item.textContent.trim(),
    );
  }

  function errorTexts(container: Element | null): string[] {
    return Array.from(container?.querySelectorAll('.error') ?? []).map((error) =>
      error.textContent.trim(),
    );
  }

  async function type(input: HTMLInputElement, value: string): Promise<void> {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function choose(field: HTMLElement, option: string): Promise<void> {
    await selectOption(field, option === '' ? 'Select' : option);
  }

  async function update(change: (host: Host) => void): Promise<void> {
    change(host);
    await fixture.whenStable();
  }

  async function render(setup: (host: Host) => void = () => undefined): Promise<void> {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    setup(host);
    await fixture.whenStable();
  }

  /** Simulates the answer of a save that failed: the host goes through "saving", then shows the errors. */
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

  async function save(): Promise<void> {
    button('Save').click();
    await fixture.whenStable();
  }

  describe('adding', () => {
    beforeEach(async () => {
      await render();
    });

    it('is a dialog titled "Add team member" with the "optional fields" intro', () => {
      const dialog = requireElement(root(), 'dialog', HTMLDialogElement);

      expect(dialog.open).toBe(true);
      expect(root().querySelector('h2')?.textContent).toBe('Add team member');
      expect(dialog.getAttribute('aria-labelledby')).toBe(root().querySelector('h2')?.id);
      expect(root().querySelector('.intro')?.textContent).toBe(
        'Fields marked (optional) can be left blank.',
      );
    });

    it('starts with the cursor in Name', () => {
      expect(document.activeElement).toBe(nameInput());
    });

    it('pre-fills the weekly capacity with the default from the rules (AC 2)', () => {
      expect(hoursInput().value).toBe('40');
    });

    it('starts with one empty skill row with "Select" chosen', () => {
      expect(rowNameInput(1).value).toBe('');
      expect(shownProficiency(1)).toBe('Select');
    });

    it('labels every field', () => {
      const labels = Array.from(root().querySelectorAll('label')).map((label) => label.textContent);

      expect(labels).toEqual([
        'Name',
        'Team',
        'Weekly capacity (hours)',
        'Total years of experience (optional)',
        'Name',
        'Proficiency',
        'Years (optional)',
      ]);
      for (const control of Array.from(root().querySelectorAll('input, select'))) {
        expect(root().querySelector(`label[for="${control.id}"]`)).not.toBeNull();
      }
    });

    it('offers Cancel then Save in the footer', () => {
      const labels = Array.from(root().querySelectorAll('footer button')).map((candidate) =>
        candidate.textContent.trim(),
      );

      expect(labels).toEqual(['Cancel', 'Save']);
    });
  });

  describe('the weekly capacity field', () => {
    function hoursHintText(): string | undefined {
      return root().querySelector(`#${hoursInput().id}-hint`)?.textContent;
    }

    it('shows the default, maximum and decimals limit from the rules in its hint (add)', async () => {
      await render();

      expect(hoursHintText()).toBe(
        'New members start at 40 hours. Up to 60 hours, with at most 2 decimal places, for example 37.5.',
      );
    });

    it('leaves the default out of the hint when editing', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set(mei);
      });

      expect(hoursHintText()).toBe(
        'Up to 60 hours, with at most 2 decimal places, for example 37.5.',
      );
    });

    it('says "1 decimal place" for a limit of 1', async () => {
      await render((current) => {
        current.rules.set({ ...defaultRules, maximumWeeklyCapacityDecimalPlaces: 1 });
      });

      expect(hoursHintText()).toContain('with at most 1 decimal place, for example');
    });

    it('says "whole hours only" for a limit of 0, and drops the example', async () => {
      await render((current) => {
        current.rules.set({ ...defaultRules, maximumWeeklyCapacityDecimalPlaces: 0 });
      });

      expect(hoursHintText()).toBe(
        'New members start at 40 hours. Up to 60 hours, whole hours only.',
      );
    });

    it('follows the rules, so other limits show up as given', async () => {
      await render((current) => {
        current.rules.set({
          ...defaultRules,
          defaultWeeklyCapacityHours: 35,
          maximumWeeklyCapacityHours: 48,
          maximumWeeklyCapacityDecimalPlaces: 3,
        });
      });

      expect(hoursInput().value).toBe('35');
      expect(hoursHintText()).toBe(
        'New members start at 35 hours. Up to 48 hours, with at most 3 decimal places, for example 37.5.',
      );
    });

    it('is a text input with decimal keyboard and no step, min or max', async () => {
      await render();

      expect(hoursInput().type).toBe('text');
      expect(hoursInput().getAttribute('inputmode')).toBe('decimal');
      expect(hoursInput().hasAttribute('step')).toBe(false);
      expect(hoursInput().hasAttribute('min')).toBe(false);
      expect(hoursInput().hasAttribute('max')).toBe(false);
    });

    it('links the hint to the input with aria-describedby', async () => {
      await render();

      expect(hoursInput().getAttribute('aria-describedby')).toBe(`${hoursInput().id}-hint`);
    });
  });

  describe('proficiency scale from the rules (D10)', () => {
    it('offers Select and one option per whole number, here 1 to 3', async () => {
      await render((current) => {
        current.rules.set({ ...defaultRules, minimumProficiency: 1, maximumProficiency: 3 });
      });

      await openOptionList(rowProficiency(1));
      const options = optionLabels(rowProficiency(1));

      expect(options).toEqual(['Select', '1', '2', '3']);
      expect(root().querySelector('.group .hint')?.textContent.trim()).toContain(
        'Proficiency: 1 is the lowest, 3 the highest.',
      );
    });
  });

  describe('editing', () => {
    beforeEach(async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set(mei);
      });
    });

    it('is titled "Edit {name}"', () => {
      expect(root().querySelector('h2')?.textContent).toBe('Edit Mei Lin');
    });

    it('starts with the member name, hours and skills in entry order (AC 3)', () => {
      expect(nameInput().value).toBe('Mei Lin');
      expect(hoursInput().value).toBe('37.5');
      expect([rowNameInput(1).value, rowNameInput(2).value]).toEqual(['Python', 'Docker']);
      expect([shownProficiency(1), shownProficiency(2)]).toEqual(['5', '3']);
    });

    it('pre-fills 40 for the API value 40.00', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set({ ...mei, weeklyCapacityHours: 40.0 });
      });

      expect(hoursInput().value).toBe('40');
    });

    it('sends the changed values as an update request', async () => {
      await type(nameInput(), 'Mei Lin-Wong');
      await type(hoursInput(), '30');
      await choose(rowProficiency(2), '4');

      await save();

      expect(host.submissions()).toEqual([
        {
          name: 'Mei Lin-Wong',
          teamId: null,
          weeklyCapacityHours: 30,
          yearsOfExperience: null,
          skills: [
            { name: 'Python', proficiency: 5, yearsOfExperience: null },
            { name: 'Docker', proficiency: 4, yearsOfExperience: null },
          ],
        },
      ]);
    });
  });

  describe('team', () => {
    function teamField(): HTMLElement {
      const control = requireElement(root(), '[id$="-team"][role="combobox"]', HTMLElement);
      return control.closest<HTMLElement>('rm-select-field') ?? control;
    }

    it('offers No team first, then each team by name, with a hint', async () => {
      await render();
      await openOptionList(teamField());

      expect(optionLabels(teamField())).toEqual(['No team', 'Payments', 'Mobile']);
      expect(teamField().textContent).toContain('A member can be in one team.');
    });

    it('starts on No team and sends null for it', async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');

      await save();

      expect(comboboxOf(teamField()).textContent.trim()).toBe('No team');
      expect(host.submissions()[0]?.teamId).toBeNull();
    });

    it('sends the id of the chosen team', async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');
      await selectOption(teamField(), 'Mobile');

      await save();

      expect(host.submissions()[0]?.teamId).toBe('t-mob');
    });

    it('starts on the team of the member being edited', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set({ ...mei, teamId: 't-pay', teamName: 'Payments' });
      });

      expect(comboboxOf(teamField()).textContent.trim()).toBe('Payments');
    });

    it('shows an API error on the team under the field', async () => {
      await render();
      await failSave({ teamId: ['This team no longer exists.'] });

      expect(errorTexts(teamField())).toEqual(['Error: This team no longer exists.']);
    });
  });

  describe('years of experience', () => {
    beforeEach(async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');
    });

    it('hints the range from the rules and starts empty', () => {
      expect(totalYearsInput().value).toBe('');
      expect(root().textContent).toContain('Whole years from 0 to 50. Leave blank if not known.');
    });

    it('sends the years typed, in total and per skill', async () => {
      await type(totalYearsInput(), '8');
      await type(rowYearsInput(1), '5');

      await save();

      expect(host.submissions()[0]?.yearsOfExperience).toBe(8);
      expect(host.submissions()[0]?.skills[0]?.yearsOfExperience).toBe(5);
    });

    it('sends null for blank years', async () => {
      await save();

      expect(host.submissions()[0]?.yearsOfExperience).toBeNull();
      expect(host.submissions()[0]?.skills[0]?.yearsOfExperience).toBeNull();
    });

    it('sends out-of-range whole numbers for the API to judge', async () => {
      await type(totalYearsInput(), '51');
      await type(rowYearsInput(1), '-1');

      await save();

      expect(host.submissions()[0]?.yearsOfExperience).toBe(51);
      expect(host.submissions()[0]?.skills[0]?.yearsOfExperience).toBe(-1);
    });

    it('rejects years that are not whole numbers and sends nothing', async () => {
      await type(totalYearsInput(), '5.5');
      await type(rowYearsInput(1), 'five');

      await save();

      expect(host.submissions()).toEqual([]);
      expect(errorTexts(totalYearsInput().closest('rm-number-field'))).toEqual([
        'Error: Enter whole years, for example 5.',
      ]);
      expect(errorTexts(rowYearsInput(1).closest('rm-number-field'))).toEqual([
        'Error: Enter whole years, for example 5.',
      ]);
      expect(summaryItems()).toEqual([
        'Enter whole years, for example 5.',
        'Skill 1: Enter whole years, for example 5.',
      ]);
    });

    it('shows the API range and skill-above-total messages under their fields and in order', async () => {
      await failSave({
        'skills[0].yearsOfExperience': ['row'],
        yearsOfExperience: ['total'],
        name: ['name'],
      });

      expect(errorTexts(totalYearsInput().closest('rm-number-field'))).toEqual(['Error: total']);
      expect(errorTexts(rowYearsInput(1).closest('rm-number-field'))).toEqual(['Error: row']);
      expect(summaryItems()).toEqual(['name', 'total', 'Skill 1: row']);
    });

    it('drops the total years message when that field is edited', async () => {
      await failSave({ yearsOfExperience: ['total'] });

      await type(totalYearsInput(), '3');

      expect(host.edited()).toEqual(['yearsOfExperience']);
    });

    it('pre-fills both from the member in edit mode', async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set({
          id: 'm',
          name: 'Mei Lin',
          teamId: null,
          teamName: null,
          weeklyCapacityHours: 40,
          yearsOfExperience: 8,
          skills: [{ name: 'Python', proficiency: 5, yearsOfExperience: 3 }],
        });
      });

      expect(totalYearsInput().value).toBe('8');
      expect(rowYearsInput(1).value).toBe('3');
    });
  });

  describe('saving', () => {
    beforeEach(async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');
    });

    it('sends the hours even when they were not changed (add mode)', async () => {
      await save();

      expect(host.submissions()).toEqual([
        {
          name: 'Mei Lin',
          teamId: null,
          weeklyCapacityHours: 40,
          yearsOfExperience: null,
          skills: [{ name: 'Python', proficiency: 5, yearsOfExperience: null }],
        },
      ]);
    });

    it('sends 37.5 as typed (A2)', async () => {
      await type(hoursInput(), '37.5');

      await save();

      expect(host.submissions()[0]?.weeklyCapacityHours).toBe(37.5);
    });

    it('sends 37.25 as typed (D16)', async () => {
      await type(hoursInput(), '37.25');

      await save();

      expect(host.submissions()[0]?.weeklyCapacityHours).toBe(37.25);
    });

    it('sends 37.125 unrounded: the API decides about decimals, not the UI (D16)', async () => {
      await type(hoursInput(), '37.125');

      await save();

      expect(host.submissions()[0]?.weeklyCapacityHours).toBe(37.125);
      expect(root().querySelector('rm-error-summary .panel')).toBeNull();
    });

    it('sends values the API will reject, such as 0 and 61, so the API reports them (AC 4)', async () => {
      await type(hoursInput(), '61');
      await save();
      await type(hoursInput(), '0');
      await save();

      expect(host.submissions().map((request) => request.weeklyCapacityHours)).toEqual([61, 0]);
    });

    it('sends an empty name and an empty skill name so the API reports them (AC 5)', async () => {
      await type(nameInput(), '');
      await type(rowNameInput(1), '');

      await save();

      expect(host.submissions()).toHaveLength(1);
      expect(host.submissions()[0]?.name).toBe('');
      expect(host.submissions()[0]?.skills[0]?.name).toBe('');
    });

    it('sends the same name as another member without any warning (A1)', async () => {
      await save();

      expect(host.submissions()).toHaveLength(1);
      expect(root().querySelector('rm-error-summary .panel')).toBeNull();
    });

    it('sends every row, including a duplicate skill, and adds nothing of its own (AC 6)', async () => {
      button('Add skill').click();
      await fixture.whenStable();
      await type(rowNameInput(2), ' python ');
      await choose(rowProficiency(2), '2');

      await save();

      expect(host.submissions()[0]?.skills).toEqual([
        { name: 'Python', proficiency: 5, yearsOfExperience: null },
        { name: ' python ', proficiency: 2, yearsOfExperience: null },
      ]);
    });

    it('sends a request with Enter in a text field (native form)', async () => {
      const form = requireElement(root(), 'form', HTMLFormElement);

      form.dispatchEvent(new Event('submit', { cancelable: true }));
      await fixture.whenStable();

      expect(host.submissions()).toHaveLength(1);
    });
  });

  describe('shape checks (no request is sent)', () => {
    beforeEach(async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');
    });

    it('asks for the weekly capacity when it is empty', async () => {
      await type(hoursInput(), '  ');

      await save();

      expect(host.submissions()).toEqual([]);
      expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([
        'Error: Enter the weekly capacity in hours.',
      ]);
    });

    it.each(['abc', '37,5', '37.5.1', '4 0'])(
      'asks for a number when the capacity is "%s"',
      async (text) => {
        await type(hoursInput(), text);

        await save();

        expect(host.submissions()).toEqual([]);
        expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([
          'Error: Enter the weekly capacity as a number, for example 37.5.',
        ]);
      },
    );

    it('asks to choose a proficiency when a row still says "Select"', async () => {
      await choose(rowProficiency(1), '');

      await save();

      expect(host.submissions()).toEqual([]);
      expect(errorTexts(rowProficiency(1).closest('rm-select-field'))).toEqual([
        'Error: Choose a proficiency.',
      ]);
    });

    it('lists the shape problems in the summary and moves focus to it', async () => {
      await type(hoursInput(), 'abc');
      await choose(rowProficiency(1), '');

      await save();

      expect(root().querySelector('rm-error-summary h2')?.textContent).toBe(
        'The team member was not saved',
      );
      expect(summaryItems()).toEqual([
        'Enter the weekly capacity as a number, for example 37.5.',
        'Skill 1: Choose a proficiency.',
      ]);
      expect(document.activeElement).toBe(root().querySelector('rm-error-summary .panel'));
    });

    it('drops a shape message when its field is edited, but keeps its summary item', async () => {
      await type(hoursInput(), 'abc');
      await save();

      await type(hoursInput(), '4');

      expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([]);
      expect(hoursInput().hasAttribute('aria-invalid')).toBe(false);
      expect(summaryItems()).toEqual(['Enter the weekly capacity as a number, for example 37.5.']);
    });
  });

  describe('messages from the API', () => {
    beforeEach(async () => {
      await render();
      await type(rowNameInput(1), 'C#');
      button('Add skill').click();
      await fixture.whenStable();
    });

    it('shows the name message under Name and in the summary (AC 5)', async () => {
      await failSave({ name: ['Enter a name.'] });

      expect(errorTexts(nameInput().closest('rm-text-field'))).toEqual(['Error: Enter a name.']);
      expect(nameInput().getAttribute('aria-invalid')).toBe('true');
      expect(summaryItems()).toEqual(['Enter a name.']);
    });

    it('shows the capacity message under the hours field and in the summary (AC 4)', async () => {
      const message = 'Weekly capacity must be more than 0 and at most 60 hours.';

      await failSave({ weeklyCapacityHours: [message] });

      expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([`Error: ${message}`]);
      expect(summaryItems()).toEqual([message]);
    });

    it('shows the too-precise message for 37.125 under the hours field (D16)', async () => {
      const message = 'Weekly capacity can have at most 2 decimal places.';

      await failSave({ weeklyCapacityHours: [message] });

      expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([`Error: ${message}`]);
      expect(summaryItems()).toEqual([message]);
    });

    it('shows both capacity messages on separate lines, range first, and as two summary items (D16)', async () => {
      const range = 'Weekly capacity must be more than 0 and at most 60 hours.';
      const precision = 'Weekly capacity can have at most 2 decimal places.';

      await failSave({ weeklyCapacityHours: [range, precision] });

      expect(errorTexts(hoursInput().closest('rm-number-field'))).toEqual([
        `Error: ${range}`,
        `Error: ${precision}`,
      ]);
      expect(summaryItems()).toEqual([range, precision]);
      expect(hoursInput().getAttribute('aria-describedby')).toBe(
        `${hoursInput().id}-hint ${hoursInput().id}-error`,
      );
    });

    it('moves focus from both capacity summary items to the hours field', async () => {
      await failSave({ weeklyCapacityHours: ['one', 'two'] });

      for (const item of Array.from(
        root().querySelectorAll<HTMLButtonElement>('rm-error-summary li button'),
      )) {
        nameInput().focus();
        item.click();

        expect(document.activeElement).toBe(hoursInput());
      }
    });

    it('shows the skills group message under the Skills legend (AC 5)', async () => {
      await failSave({ skills: ['Add at least one skill.'] });

      expect(errorTexts(root().querySelector('.group'))).toEqual([
        'Error: Add at least one skill.',
      ]);
      expect(summaryItems()).toEqual(['Add at least one skill.']);
    });

    it('shows a duplicate skill under row 2 Name and as "Skill 2: ..." in the summary (AC 6)', async () => {
      const message = "' c# ' is the same skill as 'C#'.";

      await failSave({ 'skills[1].name': [message] });

      expect(errorTexts(rowNameInput(2).closest('rm-text-field'))).toEqual([`Error: ${message}`]);
      expect(errorTexts(rowNameInput(1).closest('rm-text-field'))).toEqual([]);
      expect(summaryItems()).toEqual([`Skill 2: ${message}`]);
    });

    it('shows a proficiency message under the Proficiency of its row (AC 5)', async () => {
      await failSave({ 'skills[0].proficiency': ['Proficiency must be from 1 to 5.'] });

      expect(errorTexts(rowProficiency(1).closest('rm-select-field'))).toEqual([
        'Error: Proficiency must be from 1 to 5.',
      ]);
      expect(summaryItems()).toEqual(['Skill 1: Proficiency must be from 1 to 5.']);
    });

    it('lists the summary in the form order: name, team, hours, skills, rows', async () => {
      await failSave({
        teamId: ['team'],
        'skills[1].name': ['row 2'],
        skills: ['group'],
        weeklyCapacityHours: ['hours'],
        name: ['name'],
        'skills[0].proficiency': ['row 1'],
      });

      expect(summaryItems()).toEqual([
        'name',
        'team',
        'hours',
        'group',
        'Skill 1: row 1',
        'Skill 2: row 2',
      ]);
    });

    it('shows an error key the form does not know as plain text in the summary', async () => {
      await failSave({
        '$.skills[0].proficiency': ['The value is not valid.'],
        other: ['Something else.'],
      });

      expect(summaryItems()).toEqual(['The value is not valid.', 'Something else.']);
      expect(root().querySelectorAll('rm-error-summary li button')).toHaveLength(0);
    });

    it('shows the form message in the summary when the save failed without field errors', async () => {
      await failSave(
        {},
        'Could not save the team member. Your changes are still here; try Save again.',
      );

      expect(summaryItems()).toEqual([
        'Could not save the team member. Your changes are still here; try Save again.',
      ]);
    });

    it('keeps what the user typed after a failed save', async () => {
      await type(nameInput(), 'Mei Lin');

      await failSave({ name: ['x'] });

      expect(nameInput().value).toBe('Mei Lin');
      expect(rowNameInput(1).value).toBe('C#');
    });

    it('moves focus to the summary after a failed save, and its items to their fields', async () => {
      await failSave({ name: ['Enter a name.'], 'skills[1].name': ['Enter a skill name.'] });

      expect(document.activeElement).toBe(root().querySelector('rm-error-summary .panel'));

      Array.from(
        root().querySelectorAll<HTMLButtonElement>('rm-error-summary li button'),
      )[1]?.click();

      expect(document.activeElement).toBe(rowNameInput(2));
    });

    it('shows no summary before the first failed save', () => {
      expect(root().querySelector('rm-error-summary .panel')).toBeNull();
    });

    it('does not show the summary while a save is still running', async () => {
      await update((current) => {
        current.fieldErrors.set({ name: ['Enter a name.'] });
        current.saving.set(true);
      });

      expect(root().querySelector('rm-error-summary .panel')).toBeNull();
    });

    it('keeps the summary item of a field after the user edits that field', async () => {
      await failSave({ name: ['Enter a name.'] });

      await type(nameInput(), 'M');
      await update((current) => {
        current.fieldErrors.set({});
      });

      expect(errorTexts(nameInput().closest('rm-text-field'))).toEqual([]);
      expect(summaryItems()).toEqual(['Enter a name.']);
    });

    it('links every field with an error to its message with aria-describedby', async () => {
      await failSave({ name: ['Enter a name.'] });

      const describedBy = nameInput().getAttribute('aria-describedby') ?? '';

      expect(root().querySelector(`#${describedBy}`)?.textContent).toContain('Enter a name.');
    });
  });

  describe('telling the page which field changed', () => {
    beforeEach(async () => {
      await render();
      button('Add skill').click();
      await fixture.whenStable();
    });

    it('reports the key of an edited field that shows an API error', async () => {
      await update((current) => {
        current.fieldErrors.set({
          name: ['Enter a name.'],
          weeklyCapacityHours: ['bad'],
          'skills[1].name': ['Enter a skill name.'],
          'skills[1].proficiency': ['bad'],
        });
      });

      await type(nameInput(), 'M');
      await type(hoursInput(), '3');
      await type(rowNameInput(2), 'C');
      await choose(rowProficiency(2), '3');

      expect(host.edited()).toEqual([
        'name',
        'weeklyCapacityHours',
        'skills[1].name',
        'skills[1].proficiency',
      ]);
    });

    it('reports nothing for a field that shows no API error', async () => {
      await type(nameInput(), 'M');

      expect(host.edited()).toEqual([]);
    });

    it('reports the group key when a skill row is added', async () => {
      await update((current) => {
        current.fieldErrors.set({ skills: ['Add at least one skill.'] });
      });

      button('Add skill').click();
      await fixture.whenStable();

      expect(host.edited()).toEqual(['skills']);
    });

    it('reports every row error as stale when a row is removed, and keeps the other errors', async () => {
      await update((current) => {
        current.fieldErrors.set({
          name: ['Enter a name.'],
          'skills[0].name': ['a'],
          'skills[1].proficiency': ['b'],
        });
      });

      requireElement(root(), 'button[aria-label="Remove skill 1"]', HTMLButtonElement).click();
      await fixture.whenStable();

      expect(host.edited()).toEqual(['skills[0].name', 'skills[1].proficiency']);
    });
  });

  describe('cancelling', () => {
    beforeEach(async () => {
      await render();
    });

    it('closes without a request when Cancel is pressed', () => {
      button('Cancel').click();

      expect(host.cancellations()).toBe(1);
      expect(host.submissions()).toEqual([]);
    });

    it('closes without a request or a prompt on Escape, also after fields were changed (Q4)', async () => {
      await type(nameInput(), 'Half typed');
      await type(hoursInput(), '12');

      requireElement(root(), 'dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );

      expect(host.cancellations()).toBe(1);
      expect(host.submissions()).toEqual([]);
      expect(root().querySelector('[role="alertdialog"]')).toBeNull();
    });
  });

  describe('while saving', () => {
    beforeEach(async () => {
      await render();
      await type(nameInput(), 'Mei Lin');
      await type(rowNameInput(1), 'Python');
      await choose(rowProficiency(1), '5');
      await update((current) => {
        current.saving.set(true);
      });
    });

    it('shows Save as busy with "Saving…" and aria-disabled', () => {
      const save = button('Saving…');

      expect(save.getAttribute('aria-disabled')).toBe('true');
      expect(save.disabled).toBe(false);
    });

    it('ignores Save, Cancel and Escape', async () => {
      button('Saving…').click();
      requireElement(root(), 'form', HTMLFormElement).dispatchEvent(
        new Event('submit', { cancelable: true }),
      );
      button('Cancel').click();
      requireElement(root(), 'dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );
      await fixture.whenStable();

      expect(host.submissions()).toEqual([]);
      expect(host.cancellations()).toBe(0);
    });

    it('keeps the fields editable', async () => {
      await type(nameInput(), 'Mei Lin 2');

      expect(nameInput().value).toBe('Mei Lin 2');
    });
  });

  describe('when the member was deleted meanwhile', () => {
    beforeEach(async () => {
      await render((current) => {
        current.mode.set('edit');
        current.member.set(mei);
      });
      await update((current) => {
        current.memberGone.set(true);
      });
    });

    it('replaces the form with the message and a single Close button', () => {
      expect(root().textContent).toContain(
        'This team member no longer exists, so your changes were not saved.',
      );
      expect(root().querySelector('form')).toBeNull();
      expect(
        Array.from(root().querySelectorAll('footer button')).map((b) => b.textContent.trim()),
      ).toEqual(['Close']);
    });

    it('moves focus to Close', () => {
      expect(document.activeElement).toBe(button('Close'));
    });

    it('reports cancelled when Close is pressed', () => {
      button('Close').click();

      expect(host.cancellations()).toBe(1);
    });
  });
});
