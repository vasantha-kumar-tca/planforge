import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  comboboxOf,
  openOptionList,
  optionLabels,
  selectOption,
} from '../../../../shared/ui/testing/option-list.testing';
import {
  SkillRowsEditorComponent,
  type SkillRowDraft,
  type SkillRowEdit,
  type SkillRowErrors,
} from './skill-rows-editor.component';

@Component({
  imports: [SkillRowsEditorComponent],
  template: `
    <rm-skill-rows-editor
      idPrefix="form"
      [minimumProficiency]="minimum()"
      [maximumProficiency]="maximum()"
      [minimumYears]="0"
      [maximumYears]="maximumYears()"
      [groupErrors]="groupErrors()"
      [rowErrors]="rowErrors()"
      [(rows)]="rows"
      (rowAdded)="added.set(added() + 1)"
      (rowRemoved)="removed.set([...removed(), $event])"
      (rowEdited)="edits.set([...edits(), $event])"
    />
  `,
})
class Host {
  readonly minimum = signal(1);
  readonly maximum = signal(5);
  readonly maximumYears = signal(50);
  readonly groupErrors = signal<readonly string[]>([]);
  readonly rowErrors = signal<readonly SkillRowErrors[]>([]);
  readonly rows = signal<readonly SkillRowDraft[]>([
    { name: 'C#', proficiency: 4, years: '' },
    { name: 'Angular', proficiency: null, years: '' },
  ]);
  readonly added = signal(0);
  readonly removed = signal<readonly number[]>([]);
  readonly edits = signal<readonly SkillRowEdit[]>([]);
}

describe('SkillRowsEditorComponent', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function nameInputs(): HTMLInputElement[] {
    return Array.from(root().querySelectorAll<HTMLInputElement>('.field-name input'));
  }

  function proficiencyFields(): HTMLElement[] {
    return Array.from(root().querySelectorAll<HTMLElement>('rm-select-field'));
  }

  function proficiencyField(row: number): HTMLElement {
    const control = requireElement(root(), `#form-skill-${String(row)}-proficiency`, HTMLElement);
    return control.closest<HTMLElement>('rm-select-field') ?? control;
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}"`);
    }
    return found;
  }

  async function update(change: (host: Host) => void): Promise<void> {
    change(host);
    await fixture.whenStable();
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('shows one fieldset per row, named "Skill n", inside the "Skills" group', () => {
    const legends = Array.from(root().querySelectorAll('legend')).map(
      (legend) => legend.textContent,
    );

    expect(legends).toEqual(['Skills', 'Skill 1', 'Skill 2']);
  });

  it('sizes the years field from the configured maximum', async () => {
    const yearsField = requireElement(root(), '.field-years', HTMLElement);

    expect(yearsField.style.getPropertyValue('--number-field-chars')).toBe('2');

    await update((current) => {
      current.maximumYears.set(100);
    });

    expect(yearsField.style.getPropertyValue('--number-field-chars')).toBe('3');
  });

  it('shows each row with its name and proficiency', () => {
    expect(nameInputs().map((input) => input.value)).toEqual(['C#', 'Angular']);
    expect(proficiencyFields().map((field) => comboboxOf(field).textContent.trim())).toEqual([
      '4',
      'Select',
    ]);
  });

  it('labels every control', () => {
    const labels = Array.from(root().querySelectorAll('label')).map((label) => label.textContent);

    expect(labels).toEqual([
      'Name',
      'Proficiency',
      'Years (optional)',
      'Name',
      'Proficiency',
      'Years (optional)',
    ]);
    expect(root().querySelector('label[for="form-skill-1-name"]')).not.toBeNull();
    expect(root().querySelector('#form-skill-2-proficiency')).not.toBeNull();
  });

  describe('proficiency scale from the rules', () => {
    it('offers "Select" and one option per whole number from the minimum to the maximum', async () => {
      await update((current) => {
        current.minimum.set(1);
        current.maximum.set(3);
      });

      await openOptionList(proficiencyField(1));
      const options = optionLabels(proficiencyField(1));

      expect(options).toEqual(['Select', '1', '2', '3']);
    });

    it('states the same two values in the hint', async () => {
      await update((current) => {
        current.minimum.set(0);
        current.maximum.set(10);
      });

      expect(root().querySelector('.hint')?.textContent.trim()).toContain(
        'Proficiency: 0 is the lowest, 10 the highest.',
      );
    });
  });

  describe('adding a row', () => {
    it('appends an empty row, reports it and focuses its Name', async () => {
      button('Add skill').click();
      await fixture.whenStable();

      expect(host.rows()).toEqual([
        { name: 'C#', proficiency: 4, years: '' },
        { name: 'Angular', proficiency: null, years: '' },
        { name: '', proficiency: null, years: '' },
      ]);
      expect(host.added()).toBe(1);
      expect(nameInputs()).toHaveLength(3);
      expect(document.activeElement).toBe(nameInputs()[2]);
    });
  });

  describe('removing a row', () => {
    it('removes that row, renumbers the legends and reports its index', async () => {
      button('Remove skill 1').click();
      await fixture.whenStable();

      expect(host.rows()).toEqual([{ name: 'Angular', proficiency: null, years: '' }]);
      expect(host.removed()).toEqual([0]);
      expect(
        Array.from(root().querySelectorAll('.row-legend')).map((legend) => legend.textContent),
      ).toEqual(['Skill 1']);
    });

    it('moves focus to the Name of the row that took its place', async () => {
      button('Remove skill 1').click();
      await fixture.whenStable();

      expect(document.activeElement).toBe(nameInputs()[0]);
      expect(nameInputs()[0]?.value).toBe('Angular');
    });

    it('moves focus to the new last row when the last row was removed', async () => {
      button('Remove skill 2').click();
      await fixture.whenStable();

      expect(document.activeElement).toBe(nameInputs()[0]);
    });

    it('moves focus to Add skill when no row is left', async () => {
      await update((current) => {
        current.rows.set([{ name: 'C#', proficiency: 4, years: '' }]);
      });

      button('Remove skill 1').click();
      await fixture.whenStable();

      expect(nameInputs()).toHaveLength(0);
      expect(document.activeElement).toBe(button('Add skill'));
    });

    it('gives each Remove button a name that says which skill', () => {
      expect(button('Remove skill 2').textContent.trim()).toBe('Remove');
    });
  });

  describe('editing', () => {
    it('writes a typed name into the rows and reports which field changed', async () => {
      const input = requireElement(root(), '#form-skill-2-name', HTMLInputElement);

      input.value = 'Angular 22';
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();

      expect(host.rows()[1]).toEqual({ name: 'Angular 22', proficiency: null, years: '' });
      expect(host.edits()).toEqual([{ index: 1, property: 'name' }]);
    });

    it('writes a chosen proficiency as a number, and "Select" as none', async () => {
      await selectOption(proficiencyField(2), '3');

      expect(host.rows()[1]).toEqual({ name: 'Angular', proficiency: 3, years: '' });

      await selectOption(proficiencyField(2), 'Select');

      expect(host.rows()[1]).toEqual({ name: 'Angular', proficiency: null, years: '' });
      expect(host.edits()).toEqual([
        { index: 1, property: 'proficiency' },
        { index: 1, property: 'proficiency' },
      ]);
    });
  });

  describe('years', () => {
    it('shows an optional Years field in every row, with the bounds from the rules', () => {
      const years = requireElement(root(), '#form-skill-1-yearsOfExperience', HTMLInputElement);

      expect(
        Array.from(root().querySelectorAll('label')).filter(
          (label) => label.textContent.trim() === 'Years (optional)',
        ),
      ).toHaveLength(2);
      expect(years.getAttribute('inputmode')).toBe('numeric');
    });

    it('writes typed years into the row and reports which field changed', async () => {
      const input = requireElement(root(), '#form-skill-1-yearsOfExperience', HTMLInputElement);

      input.value = '5';
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();

      expect(host.rows()[0]).toEqual({ name: 'C#', proficiency: 4, years: '5' });
      expect(host.edits()).toEqual([{ index: 0, property: 'yearsOfExperience' }]);
    });

    it('shows the API message under the Years field of the row, linked to it', async () => {
      await update((current) => {
        current.rowErrors.set([
          {
            name: [],
            proficiency: [],
            yearsOfExperience: ['Years in this skill cannot be more than the total.'],
          },
        ]);
      });

      const input = requireElement(root(), '#form-skill-1-yearsOfExperience', HTMLInputElement);

      expect(input.getAttribute('aria-invalid')).toBe('true');
      expect(root().textContent).toContain('Years in this skill cannot be more than the total.');
    });

    it('says in the hint that skill years cannot exceed the total', () => {
      expect(root().textContent).toContain('Years in a skill cannot be more than the total years.');
    });
  });

  describe('messages from the API', () => {
    it('shows group messages under the legend, linked to the group', async () => {
      await update((current) => {
        current.groupErrors.set(['Add at least one skill.']);
      });

      const group = requireElement(root(), 'fieldset', HTMLFieldSetElement);
      const error = requireElement(root(), '.errors', HTMLElement);

      expect(error.textContent).toContain('Error: Add at least one skill.');
      expect(group.getAttribute('aria-describedby')).toBe(`form-skills-hint ${error.id}`);
    });

    it('shows row messages under the matching field, with aria-invalid and aria-describedby', async () => {
      await update((current) => {
        current.rowErrors.set([
          { name: [], proficiency: [], yearsOfExperience: [] },
          {
            name: ["' c# ' is the same skill as 'C#'."],
            proficiency: ['Proficiency must be from 1 to 5.'],
            yearsOfExperience: [],
          },
        ]);
      });

      const name = requireElement(root(), '#form-skill-2-name', HTMLInputElement);
      const proficiency = requireElement(root(), '#form-skill-2-proficiency', HTMLElement);

      expect(name.getAttribute('aria-invalid')).toBe('true');
      expect(
        root().querySelector(`#${name.getAttribute('aria-describedby') ?? ''}`)?.textContent,
      ).toContain("' c# ' is the same skill as 'C#'.");
      expect(proficiency.getAttribute('aria-invalid')).toBe('true');
      expect(
        requireElement(root(), '#form-skill-1-name', HTMLInputElement).hasAttribute('aria-invalid'),
      ).toBe(false);
    });
  });
});
