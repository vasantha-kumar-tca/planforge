import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { TeamMemberListComponent } from './team-member-list.component';

function member(overrides: Partial<TeamMember> & Pick<TeamMember, 'id' | 'name'>): TeamMember {
  return {
    weeklyCapacityHours: 40,
    yearsOfExperience: null,
    teamId: null,
    teamName: null,
    skills: [{ name: 'C#', proficiency: 5, yearsOfExperience: null }],
    ...overrides,
  };
}

const rahul = member({
  id: 'id-rahul',
  name: 'Rahul Mehta',
  weeklyCapacityHours: 40,
  skills: [
    { name: 'C#', proficiency: 5, yearsOfExperience: null },
    { name: 'ASP.NET Core', proficiency: 5, yearsOfExperience: null },
    { name: 'Angular', proficiency: 3, yearsOfExperience: null },
  ],
});
const mei = member({ id: 'id-mei', name: 'Mei Lin', weeklyCapacityHours: 37.5 });

describe('TeamMemberListComponent', () => {
  let fixture: ComponentFixture<TeamMemberListComponent>;
  let editRequests: string[];
  let deleteRequests: string[];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function items(): HTMLElement[] {
    return Array.from(root().querySelectorAll<HTMLElement>('li.member'));
  }

  function buttonNamed(name: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.getAttribute('aria-label') === name,
    );
    if (found === undefined) {
      throw new Error(`No button named "${name}"`);
    }
    return found;
  }

  async function render(members: TeamMember[]): Promise<void> {
    fixture = TestBed.createComponent(TeamMemberListComponent);
    editRequests = [];
    deleteRequests = [];
    fixture.componentInstance.editRequested.subscribe((id) => editRequests.push(id));
    fixture.componentInstance.deleteRequested.subscribe((id) => deleteRequests.push(id));
    fixture.componentRef.setInput('members', members);
    await fixture.whenStable();
  }

  it('shows the years of experience line on a card, or that it is not recorded', async () => {
    await render([
      { ...rahul, yearsOfExperience: 7 },
      { ...mei, yearsOfExperience: 1 },
      member({ id: 'z', name: 'Zed' }),
    ]);

    expect(items().map((item) => item.querySelector('.years')?.textContent)).toEqual([
      '7 years of experience',
      '1 year of experience',
      'Experience not recorded',
    ]);
  });

  it('shows the team name on a card, or No team', async () => {
    await render([{ ...rahul, teamId: 't', teamName: 'Payments' }, mei]);

    expect(items().map((item) => item.querySelector('.team')?.textContent)).toEqual([
      'Payments',
      'No team',
    ]);
  });

  it('renders one list item per member, in the order given, each with an h3 name', async () => {
    await render([rahul, mei]);

    expect(items()).toHaveLength(2);
    expect(items().map((item) => item.querySelector('h3')?.textContent)).toEqual([
      'Rahul Mehta',
      'Mei Lin',
    ]);
  });

  it('shows the weekly hours in their shortest form', async () => {
    await render([member({ id: 'a', name: 'Forty', weeklyCapacityHours: 40.0 }), mei]);

    expect(items().map((item) => item.querySelector('.hours')?.textContent)).toEqual([
      '40 h per week',
      '37.5 h per week',
    ]);
  });

  it('shows one chip per skill, in entry order, readable with its proficiency', async () => {
    await render([rahul]);

    const chips = Array.from(items()[0]?.querySelectorAll('rm-skill-chip') ?? []);

    expect(chips.map((chip) => chip.textContent.replace(/\s+/g, ' ').trim())).toEqual([
      'C#, proficiency 5',
      'ASP.NET Core, proficiency 5',
      'Angular, proficiency 3',
    ]);
  });

  it('labels the chip list "Skills"', async () => {
    await render([rahul]);

    expect(items()[0]?.querySelector('ul')?.getAttribute('aria-label')).toBe('Skills');
  });

  it('lists two members with the same name as two separate items', async () => {
    await render([member({ id: 'a', name: 'Alex Kim' }), member({ id: 'b', name: 'Alex Kim' })]);

    expect(items()).toHaveLength(2);
    expect(root().querySelectorAll('button[aria-label="Edit Alex Kim"]')).toHaveLength(2);
  });

  it('renders no items for an empty list (the page shows the empty state)', async () => {
    await render([]);

    expect(items()).toHaveLength(0);
  });

  it('gives each row Edit and Delete buttons whose names start with their visible text', async () => {
    await render([rahul]);

    expect(buttonNamed('Edit Rahul Mehta').textContent.trim()).toBe('Edit');
    expect(buttonNamed('Delete Rahul Mehta').textContent.trim()).toBe('Delete');
  });

  it('asks to edit a member by id', async () => {
    await render([rahul, mei]);

    buttonNamed('Edit Mei Lin').click();

    expect(editRequests).toEqual(['id-mei']);
    expect(deleteRequests).toEqual([]);
  });

  it('asks to delete a member by id', async () => {
    await render([rahul, mei]);

    buttonNamed('Delete Rahul Mehta').click();

    expect(deleteRequests).toEqual(['id-rahul']);
    expect(editRequests).toEqual([]);
  });

  it('puts Edit before Delete, row by row, in the tab order', async () => {
    await render([rahul, mei]);

    const order = Array.from(root().querySelectorAll('button')).map((button) =>
      button.getAttribute('aria-label'),
    );

    expect(order).toEqual([
      'Edit Rahul Mehta',
      'Delete Rahul Mehta',
      'Edit Mei Lin',
      'Delete Mei Lin',
    ]);
  });

  describe('rowElement', () => {
    it('gives the element of the member with that id, for the panel to reveal', async () => {
      await render([rahul, mei]);

      expect(fixture.componentInstance.rowElement('id-mei')).toBe(buttonNamed('Edit Mei Lin'));
    });

    it('gives nothing for an id that is not listed', async () => {
      await render([rahul]);

      expect(fixture.componentInstance.rowElement('id-mei')).toBeUndefined();
    });
  });

  describe('focusAction', () => {
    it('focuses the Edit or Delete button of the member with that id', async () => {
      await render([rahul, mei]);

      fixture.componentInstance.focusAction('id-mei', 'edit');

      expect(document.activeElement).toBe(buttonNamed('Edit Mei Lin'));

      fixture.componentInstance.focusAction('id-rahul', 'delete');

      expect(document.activeElement).toBe(buttonNamed('Delete Rahul Mehta'));
    });

    it('does nothing for an id that is not listed', async () => {
      await render([rahul]);
      const before = document.activeElement;

      fixture.componentInstance.focusAction('id-unknown', 'edit');

      expect(document.activeElement).toBe(before);
    });
  });

  describe('at 600px and wider', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    afterEach(() => {
      setViewport('narrow');
    });

    it('renders a data table instead of the list, with caption and column headers', async () => {
      await render([rahul, mei]);

      expect(root().querySelector('ul.members')).toBeNull();
      expect(root().querySelector('caption')?.textContent.trim()).toBe(
        'Team members with weekly hours, years of experience and skills',
      );
      expect(
        Array.from(root().querySelectorAll('thead th')).map((cell) => cell.textContent.trim()),
      ).toEqual(['Name', 'Team', 'Hours per week', 'Years', 'Skills', 'Actions']);
    });

    it('names each row in a row header and shows bare, right-aligned hours', async () => {
      await render([rahul, mei]);

      expect(
        Array.from(root().querySelectorAll('tbody th[scope="row"]')).map((cell) =>
          cell.textContent.trim(),
        ),
      ).toEqual(['Rahul Mehta', 'Mei Lin']);
      expect(
        Array.from(root().querySelectorAll('td.numeric:nth-child(3)')).map((cell) =>
          cell.textContent.trim(),
        ),
      ).toEqual(['40', '37.5']);
    });

    it('shows the team name in its own column, or No team', async () => {
      await render([{ ...rahul, teamId: 't', teamName: 'Payments' }, mei]);

      expect(
        Array.from(root().querySelectorAll('tbody tr')).map((row) =>
          row.querySelectorAll('td').item(0).textContent.trim(),
        ),
      ).toEqual(['Payments', 'No team']);
    });

    it('shows the total years, and a hidden "Not recorded" with an aria-hidden dash when blank', async () => {
      await render([{ ...rahul, yearsOfExperience: 7 }, mei]);

      const cells = Array.from(root().querySelectorAll('tbody tr')).map(
        (row) => row.querySelectorAll('td')[2],
      );

      expect(cells[0]?.textContent.trim()).toBe('7');
      expect(cells[1]?.querySelector('[aria-hidden="true"]')?.textContent).toBe('—');
      expect(cells[1]?.querySelector('.visually-hidden')?.textContent).toBe('Not recorded');
    });

    it('shows skill years in the chips', async () => {
      await render([
        member({
          id: 'a',
          name: 'Asha',
          skills: [{ name: 'C#', proficiency: 4, yearsOfExperience: 6 }],
        }),
      ]);

      expect(root().querySelector('rm-skill-chip .years')?.textContent).toBe('· 6 yrs');
    });

    it('keeps Edit and Delete together in one actions wrapper so they can be spaced', async () => {
      await render([rahul]);

      const wrapper = root().querySelector('td .row-actions');

      expect(wrapper?.querySelectorAll('button')).toHaveLength(2);
    });

    it('uses quiet buttons in tab order Edit then Delete, and focusAction still works', async () => {
      await render([rahul]);

      const buttons = Array.from(root().querySelectorAll('button'));
      expect(buttons.map((button) => button.dataset['action'])).toEqual(['edit', 'delete']);
      expect(buttons.every((button) => button.classList.contains('quiet'))).toBe(true);

      fixture.componentInstance.focusAction('id-rahul', 'delete');

      expect(document.activeElement).toBe(buttonNamed('Delete Rahul Mehta'));
    });
  });
});
