import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import { planningRun } from '../../testing/planning.testing';
import { PROJECT_ID } from '../../testing/projects.testing';
import { NewRunScopeComponent } from './new-run-scope.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const TEAMS_URL = '/api/resource-pool/teams';

describe('NewRunScopeComponent', () => {
  let http: HttpTestingController;
  let planning: PlanningRunStore;
  let fixture: ComponentFixture<NewRunScopeComponent>;
  let started: number;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        PlanningRunStore,
        PlanningScopeStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: new FakeEventSources().factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    planning = TestBed.inject(PlanningRunStore);
    const loading = planning.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(
      planningRun({
        status: 'PlanReady',
        scope: { mode: 'Teams', teamIds: ['team-payments'], teamNames: ['Payments'] },
      }),
    );
    await loading;

    started = 0;
    fixture = TestBed.createComponent(NewRunScopeComponent);
    fixture.componentInstance.started.subscribe(() => (started += 1));
    document.body.append(root());
    await fixture.whenStable();
  });

  afterEach(() => {
    document.body.replaceChildren();
    http.verify();
  });

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function dialog(): HTMLElement | null {
    return root().querySelector<HTMLElement>('rm-planning-scope-dialog');
  }

  async function openDialog(): Promise<void> {
    fixture.componentInstance.open();
    http.expectOne(TEAMS_URL).flush([
      { id: 'team-payments', name: 'Payments', memberCount: 3 },
      { id: 'team-mobile', name: 'Mobile', memberCount: 2 },
    ]);
    await fixture.whenStable();
  }

  async function press(label: string): Promise<void> {
    const button = Array.from(root().querySelectorAll<HTMLButtonElement>('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (button === undefined) {
      throw new Error(`No button "${label}".`);
    }
    button.click();
    await fixture.whenStable();
  }

  it('shows nothing until it is opened', () => {
    expect(dialog()).toBeNull();
  });

  it('starts from the scope of the latest run and sends nothing yet', async () => {
    await openDialog();

    const checked = Array.from(root().querySelectorAll<HTMLInputElement>('input:checked')).map(
      (input) => root().querySelector(`label[for="${input.id}"]`)?.textContent.trim(),
    );
    expect(checked).toEqual(['Teams', expect.stringContaining('Payments')]);
    expect(started).toBe(0);
  });

  it('closes without starting when it is cancelled', async () => {
    await openDialog();

    await press('Cancel');

    expect(dialog()).toBeNull();
    expect(started).toBe(0);
  });

  it('closes and reports the start once the API accepted the run', async () => {
    await openDialog();

    await press('Start planning');
    const post = http.expectOne({ method: 'POST', url: RUNS_URL });
    expect(post.request.body).toEqual({ mode: 'Teams', teamIds: ['team-payments'] });
    post.flush({ runId: 'next' });
    await vi.waitFor(() => {
      http
        .expectOne(`${RUNS_URL}/next`)
        .flush(planningRun({ runId: 'next', status: 'AwaitingBlueprintReview' }));
    });

    await vi.waitFor(() => {
      expect(started).toBe(1);
    });
    await fixture.whenStable();
    expect(dialog()).toBeNull();
  });

  it('stays open with the message when the API refuses the scope', async () => {
    await openDialog();

    await press('Start planning');
    http
      .expectOne({ method: 'POST', url: RUNS_URL })
      .flush(
        {
          title: 'Unprocessable',
          status: 422,
          code: 'Planning.ScopeHasNoMembers',
          detail: 'Payments has no members.',
        },
        { status: 422, statusText: 'Unprocessable Content' },
      );

    await vi.waitFor(() => {
      expect(dialog()?.textContent).toContain('Payments has no members.');
    });
    expect(started).toBe(0);
  });

  it('closes and leaves the message to the page when the start is refused for another reason', async () => {
    await openDialog();

    await press('Start planning');
    http
      .expectOne({ method: 'POST', url: RUNS_URL })
      .flush(
        {
          title: 'Unprocessable',
          status: 422,
          code: 'Planning.NoReadyDocuments',
          detail: 'No document is ready.',
        },
        { status: 422, statusText: 'Unprocessable Content' },
      );

    await vi.waitFor(() => {
      expect(started).toBe(1);
    });
    await fixture.whenStable();
    expect(dialog()).toBeNull();
    expect(planning.error()).toBe('No document is ready.');
  });
});
