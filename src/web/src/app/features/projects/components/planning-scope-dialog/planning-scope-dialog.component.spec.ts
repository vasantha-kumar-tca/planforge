import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { type TeamsState } from '../../data-access/planning-scope.store';
import {
  type PlanningScope,
  type StartPlanningRunRequest,
  type TeamOption,
} from '../../models/planning.model';
import { PlanningScopeDialogComponent } from './planning-scope-dialog.component';

const PAYMENTS: TeamOption = { id: 'team-payments', name: 'Payments', memberCount: 3 };
const MOBILE: TeamOption = { id: 'team-mobile', name: 'Mobile', memberCount: 2 };
const EMPTY: TeamOption = { id: 'team-empty', name: 'Platform', memberCount: 0 };

describe('PlanningScopeDialogComponent', () => {
  let fixture: ComponentFixture<PlanningScopeDialogComponent>;
  let started: StartPlanningRunRequest[];
  let cancelled: number;
  let retried: number;

  async function open(
    teams: readonly TeamOption[] = [PAYMENTS, MOBILE, EMPTY],
    teamsState: TeamsState = 'ready',
    initialScope: PlanningScope | null = null,
  ): Promise<void> {
    fixture = TestBed.createComponent(PlanningScopeDialogComponent);
    fixture.componentRef.setInput('teams', teams);
    fixture.componentRef.setInput('teamsState', teamsState);
    fixture.componentRef.setInput('initialScope', initialScope);
    fixture.componentInstance.start.subscribe((request) => started.push(request));
    fixture.componentInstance.cancelled.subscribe(() => (cancelled += 1));
    fixture.componentInstance.retryTeams.subscribe(() => (retried += 1));
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
  }

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function labelOf(input: HTMLInputElement): string {
    return root().querySelector(`label[for="${input.id}"]`)?.textContent.trim() ?? '';
  }

  function radio(label: string): HTMLInputElement {
    const input = Array.from(root().querySelectorAll<HTMLInputElement>('input[type="radio"]')).find(
      (candidate) => labelOf(candidate) === label,
    );
    if (input === undefined) {
      throw new Error(`No radio "${label}".`);
    }
    return input;
  }

  function checkbox(label: string): HTMLInputElement {
    const input = Array.from(
      root().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'),
    ).find((candidate) => labelOf(candidate).startsWith(label));
    if (input === undefined) {
      throw new Error(`No checkbox "${label}".`);
    }
    return input;
  }

  function startButton(): HTMLButtonElement {
    const button = root().querySelector<HTMLButtonElement>('button[type="submit"]');
    if (button === null) {
      throw new Error('No start button.');
    }
    return button;
  }

  async function choose(label: string): Promise<void> {
    radio(label).click();
    await fixture.whenStable();
  }

  beforeEach(() => {
    started = [];
    cancelled = 0;
    retried = 0;
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('offers the three scopes with Entire pool chosen and focused', async () => {
    await open();

    expect(root().querySelector('dialog h2')?.textContent.trim()).toBe('Plan with');
    expect(radio('Entire pool').checked).toBe(true);
    expect(radio('Teams').checked).toBe(false);
    expect(radio('Best technology').checked).toBe(false);
    await vi.waitFor(() => {
      expect(document.activeElement).toBe(radio('Entire pool'));
    });
  });

  describe('starting from the scope of the last run', () => {
    it('chooses its mode', async () => {
      await open([PAYMENTS, MOBILE], 'ready', {
        mode: 'BestTechnology',
        teamIds: [],
        teamNames: [],
      });

      expect(radio('Best technology').checked).toBe(true);
      expect(radio('Entire pool').checked).toBe(false);
    });

    it('picks the teams it used and skips teams that no longer exist', async () => {
      await open([PAYMENTS, MOBILE], 'ready', {
        mode: 'Teams',
        teamIds: ['team-payments', 'team-deleted'],
        teamNames: ['Payments', 'Deleted team'],
      });

      expect(radio('Teams').checked).toBe(true);
      expect(checkbox('Payments').checked).toBe(true);
      expect(checkbox('Mobile').checked).toBe(false);
      startButton().click();
      expect(started).toEqual([{ mode: 'Teams', teamIds: ['team-payments'] }]);
    });

    it('picks a team that was renamed since', async () => {
      await open([{ ...PAYMENTS, name: 'Billing' }, MOBILE], 'ready', {
        mode: 'Teams',
        teamIds: ['team-payments'],
        teamNames: ['Payments'],
      });

      expect(checkbox('Billing').checked).toBe(true);
      expect(checkbox('Mobile').checked).toBe(false);
    });

    it('does not pick another team that took the old name', async () => {
      await open([{ ...MOBILE, name: 'Payments' }], 'ready', {
        mode: 'Teams',
        teamIds: ['team-payments'],
        teamNames: ['Payments'],
      });

      expect(checkbox('Payments').checked).toBe(false);
      expect(startButton().getAttribute('aria-disabled')).toBe('true');
    });

    it('asks for a team when every team it used is gone', async () => {
      await open([MOBILE], 'ready', {
        mode: 'Teams',
        teamIds: ['team-deleted'],
        teamNames: ['Deleted team'],
      });

      expect(radio('Teams').checked).toBe(true);
      expect(startButton().getAttribute('aria-disabled')).toBe('true');
      expect(root().textContent).toContain('Pick at least one team to start.');
    });
  });

  it('shows the team choices only once Teams is chosen', async () => {
    await open();
    expect(root().querySelectorAll('input[type="checkbox"]')).toHaveLength(0);

    await choose('Teams');

    expect(root().querySelectorAll('input[type="checkbox"]')).toHaveLength(3);
    expect(root().textContent).toContain('3 members');
  });

  it('disables a team without members and says why', async () => {
    await open();
    await choose('Teams');

    const empty = checkbox('Platform');

    expect(empty.disabled).toBe(true);
    const hintId = empty.getAttribute('aria-describedby');
    expect(root().querySelector(`#${String(hintId)}`)?.textContent).toBe('No members');
  });

  it('starts the entire pool without teams', async () => {
    await open();

    startButton().click();

    expect(started).toEqual([{ mode: 'EntirePool', teamIds: [] }]);
  });

  it('starts best technology without teams', async () => {
    await open();
    await choose('Best technology');

    startButton().click();

    expect(started).toEqual([{ mode: 'BestTechnology', teamIds: [] }]);
  });

  it('starts the picked teams', async () => {
    await open();
    await choose('Teams');
    checkbox('Payments').click();
    checkbox('Mobile').click();
    await fixture.whenStable();

    startButton().click();

    expect(started).toEqual([{ mode: 'Teams', teamIds: [PAYMENTS.id, MOBILE.id] }]);
  });

  it('cannot start Teams without a team, and says what is missing', async () => {
    await open();
    await choose('Teams');

    startButton().click();

    expect(started).toEqual([]);
    expect(startButton().getAttribute('aria-disabled')).toBe('true');
    const reasonId = startButton().getAttribute('aria-describedby');
    expect(root().querySelector(`#${String(reasonId)}`)?.textContent).toContain(
      'Pick at least one team',
    );
  });

  it('disables Teams and links to the Resource pool when there are no teams', async () => {
    await open([]);

    expect(radio('Teams').disabled).toBe(true);
    const link = root().querySelector('a');
    expect(link?.getAttribute('href')).toBe('/resource-pool');
    expect(link?.textContent.trim()).toBe('Go to Resource pool');
    expect(link?.closest('p')).toBeNull();
  });

  it('shows that teams are loading', async () => {
    await open([], 'loading');
    await choose('Teams');

    expect(root().querySelector('[role="status"]')?.textContent).toContain('Loading teams');
  });

  it('offers Try again when the teams could not be read', async () => {
    await open([], 'error');
    await choose('Teams');

    expect(root().querySelector('[role="alert"]')?.textContent).toContain('Could not load teams.');
    const retry = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === 'Try again',
    );
    retry?.click();

    expect(retried).toBe(1);
  });

  it('shows the refusal and moves focus to it', async () => {
    await open();
    fixture.componentRef.setInput('error', 'Pick at least one team.');
    await fixture.whenStable();

    const alert = root().querySelector('p[role="alert"]');

    expect(alert?.textContent).toContain('Pick at least one team.');
    await vi.waitFor(() => {
      expect(document.activeElement).toBe(alert);
    });
  });

  it('does not start or cancel while busy', async () => {
    await open();
    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    startButton().click();
    root()
      .querySelector('dialog')
      ?.dispatchEvent(new Event('cancel', { cancelable: true }));

    expect(started).toEqual([]);
    expect(cancelled).toBe(0);
  });

  it('reports Cancel', async () => {
    await open();

    const cancel = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === 'Cancel',
    );
    cancel?.click();

    expect(cancelled).toBe(1);
  });
});
