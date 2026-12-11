import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Subject, of, throwError } from 'rxjs';
import { ToastService } from '../../../../core/toast/toast.service';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type Team } from '../../data-access/models/team.model';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { type TeamMemberRules } from '../../data-access/models/team-member-rules.model';
import { ResourcePoolApiService } from '../../data-access/resource-pool-api.service';
import { ResourcePoolStatusStore } from '../../data-access/resource-pool-status.store';
import { ResourcePoolStore } from '../../data-access/resource-pool.store';
import { TeamStore } from '../../data-access/team.store';
import { TeamListComponent } from '../../components/team-list/team-list.component';
import { TeamsSectionComponent } from './teams-section.component';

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

const platform: Team = { id: 'team-platform', name: 'Platform', memberCount: 1 };
const web: Team = { id: 'team-web', name: 'Web', memberCount: 0 };
const zoe: TeamMember = {
  id: 'id-zoe',
  name: 'Zoe',
  weeklyCapacityHours: 40,
  yearsOfExperience: null,
  teamId: platform.id,
  teamName: platform.name,
  skills: [],
};

describe('TeamsSectionComponent', () => {
  const api = {
    listMembers: vi.fn<ResourcePoolApiService['listMembers']>(),
    getRules: vi.fn<ResourcePoolApiService['getRules']>(),
    listTeams: vi.fn<ResourcePoolApiService['listTeams']>(),
    createTeam: vi.fn<ResourcePoolApiService['createTeam']>(),
    deleteTeam: vi.fn<ResourcePoolApiService['deleteTeam']>(),
  };
  let fixture: ComponentFixture<TeamsSectionComponent>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  async function render(teams: Team[]): Promise<void> {
    api.listMembers.mockReturnValue(of([zoe]));
    api.getRules.mockReturnValue(of(rules));
    api.listTeams.mockReturnValue(of(teams));
    await TestBed.inject(ResourcePoolStore).loadPool();
    await TestBed.inject(TeamStore).loadTeams();
    fixture = TestBed.createComponent(TeamsSectionComponent);
    document.body.append(root());
    await fixture.whenStable();
  }

  function teamList(): TeamListComponent {
    const list = fixture.debugElement.query(By.directive(TeamListComponent));
    return list.injector.get(TeamListComponent);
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
        ToastService,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
  });

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('counts the teams in the panel heading', async () => {
    await render([platform, web]);

    expect(requireElement(root(), 'h2', HTMLElement).textContent.trim()).toBe('Teams (2)');
    expect(teamList()).toBeTruthy();
  });

  it('shows skeleton rows while the teams load', async () => {
    api.listTeams.mockReturnValue(new Subject<Team[]>());
    const loading = TestBed.inject(TeamStore).loadTeams();
    fixture = TestBed.createComponent(TeamsSectionComponent);
    await fixture.whenStable();

    expect(root().querySelector('rm-skeleton-rows')).not.toBeNull();
    expect(root().querySelector('rm-team-list')).toBeNull();
    void loading;
  });

  it('invites the first team when there are none', async () => {
    await render([]);

    expect(root().querySelector('rm-empty-state h3')?.textContent.trim()).toBe('No teams yet');
    expect(button('New team')).toBeTruthy();
  });

  it('says the teams could not be loaded and tries again', async () => {
    api.listTeams.mockReturnValue(throwError(() => new Error('down')));
    await TestBed.inject(TeamStore).loadTeams();
    fixture = TestBed.createComponent(TeamsSectionComponent);
    await fixture.whenStable();

    expect(root().querySelector('rm-error-state h3')?.textContent.trim()).toBe(
      'Could not load teams',
    );

    api.listTeams.mockReturnValue(of([platform]));
    button('Try again').click();
    await vi.waitFor(() => {
      expect(root().querySelector('rm-team-list')).not.toBeNull();
    });
  });

  it('creates a team from the dialog and moves focus to its Members button', async () => {
    await render([]);
    api.createTeam.mockReturnValue(of(web));

    button('New team').click();
    await fixture.whenStable();
    const name = requireElement(root(), 'dialog input', HTMLInputElement);
    name.value = 'Web';
    name.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    button('Create team').click();
    await fixture.whenStable();

    expect(api.createTeam).toHaveBeenCalledWith('Web');
    expect(root().querySelector('rm-team-name-dialog')).toBeNull();
    await vi.waitFor(() => {
      expect(document.activeElement?.getAttribute('data-action')).toBe('members');
    });
  });

  it('returns focus to the New team button when the dialog is cancelled', async () => {
    await render([]);

    button('New team').click();
    await fixture.whenStable();
    button('Cancel').click();
    await fixture.whenStable();

    await vi.waitFor(() => {
      expect(document.activeElement).toBe(button('New team'));
    });
  });

  it('asks before deleting a team and says what happens to its members', async () => {
    await render([platform, web]);

    fixture.debugElement
      .query(By.directive(TeamListComponent))
      .triggerEventHandler('delete', platform.id);
    await fixture.whenStable();

    const dialog = requireElement(root(), 'rm-confirm-dialog dialog', HTMLElement);
    expect(dialog.textContent).toContain('Delete Platform?');
    expect(dialog.textContent).toContain('1 member stays in the pool with no team.');
    expect(api.deleteTeam).not.toHaveBeenCalled();
  });

  it('deletes the team on confirm and focuses the panel heading', async () => {
    await render([platform, web]);
    api.deleteTeam.mockReturnValue(of(null));
    fixture.debugElement
      .query(By.directive(TeamListComponent))
      .triggerEventHandler('delete', web.id);
    await fixture.whenStable();

    button('Delete team').click();
    await fixture.whenStable();

    expect(api.deleteTeam).toHaveBeenCalledWith(web.id);
    await vi.waitFor(() => {
      expect(document.activeElement).toBe(requireElement(root(), 'h2', HTMLElement));
    });
    expect(requireElement(root(), 'h2', HTMLElement).textContent.trim()).toBe('Teams (1)');
  });

  it('keeps the dialog open and shows why when the delete fails', async () => {
    await render([platform]);
    api.deleteTeam.mockReturnValue(throwError(() => new Error('down')));
    fixture.debugElement
      .query(By.directive(TeamListComponent))
      .triggerEventHandler('delete', platform.id);
    await fixture.whenStable();

    button('Delete team').click();
    await fixture.whenStable();

    expect(root().querySelector('rm-confirm-dialog [role="alert"]')?.textContent).toContain(
      'Platform',
    );
  });
});
