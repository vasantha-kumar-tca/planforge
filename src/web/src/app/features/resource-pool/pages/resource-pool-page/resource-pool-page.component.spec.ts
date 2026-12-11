import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import {
  chooseOption,
  optionLabels,
  openOptionList,
} from '../../../../shared/ui/testing/option-list.testing';
import { selectOption } from '../../../../shared/ui/testing/option-list.testing';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { type TeamMemberRules } from '../../data-access/models/team-member-rules.model';
import { ResourcePoolApiService } from '../../data-access/resource-pool-api.service';
import { ResourcePoolStatusStore } from '../../data-access/resource-pool-status.store';
import { ResourcePoolStore } from '../../data-access/resource-pool.store';
import { TeamStore } from '../../data-access/team.store';
import { ResourcePoolPageComponent } from './resource-pool-page.component';

const rules: TeamMemberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 2,
  minimumProficiency: 1,
  maximumProficiency: 5,
  minimumYearsOfExperience: 0,
  maximumYearsOfExperience: 50,
  maxTeamNameLength: 60,
};

function member(id: string, name: string): TeamMember {
  return {
    id,
    name,
    teamId: null,
    teamName: null,
    weeklyCapacityHours: 40,
    yearsOfExperience: null,
    skills: [{ name: 'C#', proficiency: 4, yearsOfExperience: null }],
  };
}

const zoe = member('id-zoe', 'Zoe');
const adam = member('id-adam', 'Adam');

describe('ResourcePoolPageComponent', () => {
  const api = {
    listMembers: vi.fn<ResourcePoolApiService['listMembers']>(),
    getRules: vi.fn<ResourcePoolApiService['getRules']>(),
    addMember: vi.fn<ResourcePoolApiService['addMember']>(),
    updateMember: vi.fn<ResourcePoolApiService['updateMember']>(),
    deleteMember: vi.fn<ResourcePoolApiService['deleteMember']>(),
    getPoolSkills: vi.fn<ResourcePoolApiService['getPoolSkills']>(),
    listAliasGroups: vi.fn<ResourcePoolApiService['listAliasGroups']>(),
    listTeams: vi.fn<ResourcePoolApiService['listTeams']>(),
  };
  let fixture: ComponentFixture<ResourcePoolPageComponent>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function names(): string[] {
    return Array.from(root().querySelectorAll('.members .member > .name')).map((name) =>
      name.textContent.trim(),
    );
  }

  function rowButton(action: 'edit' | 'delete', id: string): HTMLButtonElement {
    return requireElement(
      root(),
      `button[data-action="${action}"][data-member-id="${id}"]`,
      HTMLButtonElement,
    );
  }

  function dialogButton(label: string): HTMLButtonElement {
    const buttons = Array.from(
      root().querySelectorAll('rm-confirm-dialog.member-dialog footer button'),
    );
    const match = buttons.find((button) => button.textContent.trim() === label);
    if (!(match instanceof HTMLButtonElement)) {
      throw new Error(`No "${label}" button in the confirm dialog.`);
    }
    return match;
  }

  async function openPage(...members: TeamMember[]): Promise<void> {
    api.listMembers.mockReturnValue(of(members));
    api.getRules.mockReturnValue(of(rules));
    api.listTeams.mockReturnValue(of([]));
    fixture = TestBed.createComponent(ResourcePoolPageComponent);
    await fixture.whenStable();
  }

  async function click(button: HTMLElement): Promise<void> {
    button.click();
    await fixture.whenStable();
  }

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [
        ResourcePoolStatusStore,
        ResourcePoolStore,
        TeamStore,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
  });

  it('shows the empty state with an add button when the pool is empty', async () => {
    await openPage();

    expect(root().textContent).toContain('No team members yet');
    expect(root().querySelector('.members')).toBeNull();
  });

  it('keeps a visually hidden status region in the page from the first render', () => {
    api.listMembers.mockReturnValue(new Subject());
    api.getRules.mockReturnValue(of(rules));
    api.listTeams.mockReturnValue(of([]));
    fixture = TestBed.createComponent(ResourcePoolPageComponent);
    fixture.detectChanges();

    const region = requireElement(root(), '[role="status"]', HTMLElement);

    expect(region.classList.contains('visually-hidden')).toBe(true);
    expect(region.textContent.trim()).toBe('Loading the resource pool…');
  });

  describe('the one scroll root', () => {
    function scrollRoots(): Element[] {
      return Array.from(root().querySelectorAll('[data-scroll-root]'));
    }

    it('is single when the pool is populated', async () => {
      await openPage(zoe);

      expect(scrollRoots()).toHaveLength(1);
      expect(scrollRoots()[0]?.querySelector('rm-team-member-list')).not.toBeNull();
    });

    it('is single when the pool is empty', async () => {
      await openPage();

      expect(scrollRoots()).toHaveLength(1);
    });

    it('is single while the pool loads', () => {
      api.listMembers.mockReturnValue(new Subject());
      api.getRules.mockReturnValue(of(rules));
      api.listTeams.mockReturnValue(of([]));
      fixture = TestBed.createComponent(ResourcePoolPageComponent);
      fixture.detectChanges();

      expect(scrollRoots()).toHaveLength(1);
    });

    it('is single when the pool fails to load', async () => {
      api.listMembers.mockReturnValue(throwError(() => new Error('down')));
      api.getRules.mockReturnValue(of(rules));
      api.listTeams.mockReturnValue(of([]));
      fixture = TestBed.createComponent(ResourcePoolPageComponent);
      await fixture.whenStable();

      expect(scrollRoots()).toHaveLength(1);
    });

    it('keeps the page h1 and the count outside it, so they stay put while the list scrolls', async () => {
      await openPage(zoe);

      const header = requireElement(root(), '[rmViewHeader]', HTMLElement);
      const summary = requireElement(root(), 'rm-summary-line', HTMLElement);

      expect(header.querySelector('h1')?.textContent.trim()).toBe('Resource pool');
      expect(scrollRoots()[0]?.contains(header)).toBe(false);
      expect(scrollRoots()[0]?.contains(summary)).toBe(false);
      expect(summary.textContent.trim()).toBe('1 team member');
    });

    it('leaves the panel without a region role or a tab stop', async () => {
      await openPage(zoe);

      expect(root().querySelector('rm-fit-panel [role="region"]')).toBeNull();
      expect(root().querySelector('rm-fit-panel [tabindex="0"]')).toBeNull();
    });
  });

  it('shows no Team members heading while loading', () => {
    api.listMembers.mockReturnValue(new Subject());
    api.getRules.mockReturnValue(of(rules));
    api.listTeams.mockReturnValue(of([]));
    fixture = TestBed.createComponent(ResourcePoolPageComponent);
    fixture.detectChanges();

    expect(root().querySelector('#team-members-heading')).toBeNull();
    expect(root().textContent).toContain('Loading the resource pool…');
  });

  it('lists the members in the order the API sends them', async () => {
    await openPage(zoe, adam);

    expect(names()).toEqual(['Zoe', 'Adam']);
  });

  describe('headings', () => {
    it('puts Team members under the page h1 and shows no skills panel', async () => {
      await openPage(zoe);

      const headings = Array.from(root().querySelectorAll('h1, h2'))
        .filter((heading) => heading.closest('dialog') === null)
        .map((heading) => [heading.tagName, heading.textContent.trim()]);

      expect(headings).toEqual([
        ['H1', 'Resource pool'],
        ['H2', 'Teams (0)'],
        ['H2', 'Team members'],
      ]);
      expect(root().querySelector('rm-skills-panel')).toBeNull();
      expect(root().querySelector('rm-alias-suggestions')).toBeNull();
      expect(root().textContent).not.toContain('Skills and aliases');
      expect(api.getPoolSkills).not.toHaveBeenCalled();
      expect(api.listAliasGroups).not.toHaveBeenCalled();
    });

    it('renders the empty state heading as h3 under Team members', async () => {
      await openPage();

      const heading = requireElement(
        root(),
        'rm-fit-panel:has(#team-members-heading) rm-empty-state h3',
        HTMLElement,
      );

      expect(heading.textContent.trim()).toBe('No team members yet');
      expect(root().querySelector('rm-empty-state h2')).toBeNull();
    });

    it('renders the load error heading as h3 under Team members', async () => {
      api.listMembers.mockReturnValue(throwError(() => new Error('down')));
      api.getRules.mockReturnValue(of(rules));
      api.listTeams.mockReturnValue(of([]));
      fixture = TestBed.createComponent(ResourcePoolPageComponent);
      await fixture.whenStable();

      const heading = requireElement(root(), 'rm-error-state h3', HTMLElement);

      expect(heading.textContent.trim()).toBe('Could not load the resource pool');
      expect(root().querySelector('rm-error-state h2')).toBeNull();
    });

    it('renders the member names as h3, one level under Team members', async () => {
      await openPage(zoe, adam);

      const names = Array.from(root().querySelectorAll('h3.name')).map((name) =>
        name.textContent.trim(),
      );

      expect(names).toEqual(['Zoe', 'Adam']);
      expect(root().querySelectorAll('.members h2.name')).toHaveLength(0);
    });

    it('puts the Team members h2 in a panel', async () => {
      await openPage(zoe);

      const heading = requireElement(root(), '#team-members-heading', HTMLElement);

      expect(heading.tagName).toBe('H2');
      expect(heading.closest('rm-fit-panel')?.querySelector('rm-team-member-list')).not.toBeNull();
    });
  });

  describe('deleting a member (AC 7)', () => {
    it('asks for confirmation first, without deleting', async () => {
      await openPage(zoe, adam);

      await click(rowButton('delete', zoe.id));

      expect(root().textContent).toContain('Delete Zoe?');
      expect(api.deleteMember).not.toHaveBeenCalled();
      expect(names()).toEqual(['Zoe', 'Adam']);
    });

    it('keeps the member and returns focus to the Delete button on Cancel', async () => {
      await openPage(zoe, adam);
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Cancel'));

      expect(api.deleteMember).not.toHaveBeenCalled();
      expect(names()).toEqual(['Zoe', 'Adam']);
      expect(document.activeElement).toBe(rowButton('delete', zoe.id));
    });

    it('calls DELETE on confirm and the row disappears', async () => {
      await openPage(zoe, adam);
      api.deleteMember.mockReturnValue(of(null));
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(api.deleteMember).toHaveBeenCalledWith(zoe.id);
      expect(names()).toEqual(['Adam']);
    });

    it('moves focus to the Edit button of the next row after a delete', async () => {
      await openPage(zoe, adam);
      api.deleteMember.mockReturnValue(of(null));
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(document.activeElement).toBe(rowButton('edit', adam.id));
    });

    it('shows the busy label on the confirm button while the request runs', async () => {
      await openPage(zoe);
      const pending = new Subject<null>();
      api.deleteMember.mockReturnValue(pending);
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(root().querySelector('rm-confirm-dialog.member-dialog footer')?.textContent).toContain(
        'Deleting',
      );
      pending.next(null);
      pending.complete();
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(root().textContent).toContain('No team members yet');
      });
    });
  });

  describe('adding a member', () => {
    async function save(name: string): Promise<void> {
      await click(requireButton('Add team member'));
      const form = requireElement(root(), 'rm-team-member-form', HTMLElement);
      await type(requireElement(form, 'input[id$="-name"]', HTMLInputElement), name);
      await type(requireElement(form, 'input[id$="-skill-1-name"]', HTMLInputElement), 'C#');
      const proficiency = requireElement(
        form,
        '[id$="-skill-1-proficiency"][role="combobox"]',
        HTMLElement,
      );
      await selectOption(proficiency.closest<HTMLElement>('rm-select-field') ?? proficiency, '4');
      await click(requireButton('Save'));
    }

    function requireButton(label: string): HTMLButtonElement {
      const found = Array.from(root().querySelectorAll('button')).find(
        (button) => button.textContent.trim() === label,
      );
      if (found === undefined) {
        throw new Error(`No "${label}" button.`);
      }
      return found;
    }

    async function type(input: HTMLInputElement, value: string): Promise<void> {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    }

    it('scrolls the new member into view, focus staying put', async () => {
      await openPage(zoe);
      api.addMember.mockReturnValue(of(adam));
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');

      await save('Adam');

      expect(scrollIntoView.mock.contexts).toContain(rowButton('edit', adam.id));
      expect(scrollIntoView).toHaveBeenCalledWith({ block: 'nearest' });
      scrollIntoView.mockRestore();
    });
  });

  describe('editing a member', () => {
    it('opens the form filled with the member', async () => {
      await openPage(zoe);

      await click(rowButton('edit', zoe.id));

      const name = requireElement(root(), 'rm-team-member-form input', HTMLInputElement);
      expect(name.value).toBe('Zoe');
    });
  });
  describe('teams', () => {
    const platform = { id: 'team-platform', name: 'Platform', memberCount: 1 };
    const inPlatform: TeamMember = { ...zoe, teamId: platform.id, teamName: platform.name };

    async function openWithTeams(...members: TeamMember[]): Promise<void> {
      api.listTeams.mockReturnValue(of([platform]));
      api.listMembers.mockReturnValue(of(members));
      api.getRules.mockReturnValue(of(rules));
      fixture = TestBed.createComponent(ResourcePoolPageComponent);
      await fixture.whenStable();
    }

    function filterField(): HTMLElement {
      return requireElement(root(), '.filter rm-select-field', HTMLElement);
    }

    it('has no team filter while there are no teams', async () => {
      await openPage(zoe);

      expect(root().querySelector('.filter')).toBeNull();
    });

    it('offers All teams, each team and No team in the filter', async () => {
      await openWithTeams(inPlatform, adam);

      await openOptionList(filterField());

      expect(optionLabels(filterField())).toEqual(['All teams', 'Platform', 'No team']);
    });

    it('filters the members to one team', async () => {
      await openWithTeams(inPlatform, adam);

      await openOptionList(filterField());
      await chooseOption(filterField(), 'Platform');

      expect(names()).toEqual(['Zoe']);
    });

    it('filters the members to those without a team', async () => {
      await openWithTeams(inPlatform, adam);

      await openOptionList(filterField());
      await chooseOption(filterField(), 'No team');

      expect(names()).toEqual(['Adam']);
    });

    it('says when the filter matches nobody and offers to show all teams', async () => {
      await openWithTeams(inPlatform);

      await openOptionList(filterField());
      await chooseOption(filterField(), 'No team');

      expect(root().textContent).toContain('Every member is in a team.');
      await click(
        Array.from(root().querySelectorAll('button')).find(
          (button) => button.textContent.trim() === 'Show all teams',
        ) ?? root(),
      );
      expect(names()).toEqual(['Zoe']);
    });

    it('opens the New team dialog from the page header', async () => {
      await openPage(zoe);

      await click(requireElement(root(), '.actions button', HTMLButtonElement));

      expect(root().querySelector('rm-team-name-dialog')).not.toBeNull();
    });
  });
});
