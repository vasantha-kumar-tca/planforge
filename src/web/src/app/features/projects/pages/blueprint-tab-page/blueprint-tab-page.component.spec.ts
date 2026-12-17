import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { BlueprintPanelStore } from '../../data-access/blueprint-panel.store';
import { BlueprintReviewStore } from '../../data-access/blueprint-review.store';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { EVENT_SOURCE_FACTORY } from '../../data-access/document-events.service';
import { DocumentPreviewStore } from '../../data-access/document-preview.store';
import { rowFromDocument } from '../../data-access/document-row';
import { DocumentRowsStore } from '../../data-access/document-rows.store';
import { PlanningRunStore } from '../../data-access/planning-run.store';
import { PlanningScopeStore } from '../../data-access/planning-scope.store';
import {
  type ArchitectureView,
  type PlanningRun,
  type TechBlueprint,
} from '../../models/planning.model';
import { FakeEventSources } from '../../testing/fake-event-source.testing';
import {
  RUN_ID,
  blueprint,
  databaseChoice,
  planningRun,
  planningWarning,
  techChoice,
} from '../../testing/planning.testing';
import { architectureOf } from '../../testing/architecture.testing';
import { proposedChange } from '../../testing/blueprint-chat.testing';
import { PROJECT_ID, document as storedDocument } from '../../testing/projects.testing';
import { DocumentPreviewHostComponent } from '../document-preview-host/document-preview-host.component';
import { BlueprintTabPageComponent } from './blueprint-tab-page.component';

const RUNS_URL = `/api/projects/${PROJECT_ID}/planning-runs`;
const BLUEPRINT_URL = `${RUNS_URL}/${RUN_ID}/blueprint`;
const TEAMS_URL = '/api/resource-pool/teams';
const DECISION_URL = `${RUNS_URL}/${RUN_ID}/blueprint-decision`;

const inReview = planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' });

describe('BlueprintTabPageComponent', () => {
  let http: HttpTestingController;
  let sources: FakeEventSources;
  let planning: PlanningRunStore;
  let store: BlueprintReviewStore;

  beforeEach(() => {
    setViewport('narrow');
    sources = new FakeEventSources();
    TestBed.configureTestingModule({
      providers: [
        PlanningRunStore,
        PlanningScopeStore,
        BlueprintReviewStore,
        DocumentRowsStore,
        DocumentPreviewStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EVENT_SOURCE_FACTORY, useValue: sources.factory },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    planning = TestBed.inject(PlanningRunStore);
    store = TestBed.inject(BlueprintReviewStore);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    document.body.replaceChildren();
  });

  async function loadRun(run: PlanningRun): Promise<void> {
    const loading = planning.loadLatest(PROJECT_ID);
    http.expectOne(`${RUNS_URL}/latest`).flush(run);
    await loading;
  }

  async function loadBlueprint(draft: TechBlueprint = blueprint()): Promise<void> {
    const loading = store.load(PROJECT_ID, RUN_ID);
    http.expectOne(BLUEPRINT_URL).flush(draft);
    await loading;
  }

  async function open(): Promise<ComponentFixture<BlueprintTabPageComponent>> {
    const fixture = TestBed.createComponent(BlueprintTabPageComponent);
    fixture.componentRef.setInput('projectId', PROJECT_ID);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  async function openReview(
    draft: TechBlueprint = blueprint(),
  ): Promise<ComponentFixture<BlueprintTabPageComponent>> {
    await loadRun(inReview);
    await loadBlueprint(draft);
    return open();
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function buttonNamed(fixture: ComponentFixture<unknown>, name: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === name || candidate.getAttribute('aria-label') === name,
    );
    if (found === undefined) {
      throw new Error(`No button named ${name}.`);
    }
    return found;
  }

  function technology(fixture: ComponentFixture<unknown>, layer: string): HTMLButtonElement {
    return requireElement(root(fixture), `button[data-layer="${layer}"]`, HTMLButtonElement);
  }

  async function press(fixture: ComponentFixture<unknown>, name: string): Promise<void> {
    buttonNamed(fixture, name).click();
    await fixture.whenStable();
  }

  async function markAllReviewed(fixture: ComponentFixture<unknown>): Promise<void> {
    for (const box of Array.from(root(fixture).querySelectorAll<HTMLInputElement>('.check'))) {
      box.click();
    }
    await fixture.whenStable();
  }

  describe('before there is a blueprint', () => {
    it('shows loading rows while the run is read', async () => {
      const fixture = await open();

      expect(root(fixture).querySelector('rm-skeleton-rows')).not.toBeNull();
      expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
        'Technology blueprint',
      );
    });

    it('shows the run while the plan is built after approval', async () => {
      await loadRun(planningRun({ status: 'Running', stage: 'DecomposingTasks' }));
      const fixture = await open();

      expect(root(fixture).querySelector('rm-planning-run-panel')).not.toBeNull();
      expect(root(fixture).textContent).toContain('Building the plan…');
      expect(root(fixture).querySelector('rm-blueprint-table')).toBeNull();
    });

    it('offers to read the blueprint again when it cannot be read', async () => {
      await loadRun(inReview);
      const loading = store.load(PROJECT_ID, RUN_ID);
      http.expectOne(BLUEPRINT_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await loading;
      const fixture = await open();

      expect(root(fixture).querySelector('rm-error-state')).not.toBeNull();
      await press(fixture, 'Try again');
      http.expectOne(BLUEPRINT_URL).flush(blueprint());
      await vi.waitFor(() => {
        expect(root(fixture).querySelector('rm-blueprint-table')).not.toBeNull();
      });
    });
  });

  describe('reviewing the blueprint', () => {
    it('shows the summary and one row for each technology', async () => {
      const fixture = await openReview();

      expect(root(fixture).querySelector('rm-blueprint-summary')?.textContent).toContain(
        '2 technologies',
      );
      expect(root(fixture).querySelectorAll('tbody tr')).toHaveLength(2);
      expect(buttonNamed(fixture, 'Approve blueprint')).toBeTruthy();
      expect(root(fixture).textContent).toContain('0 of 2 reviewed');
    });

    it('opens the details of a technology in a dialog and moves focus to its heading', async () => {
      const fixture = await openReview();

      await press(fixture, 'PostgreSQL');

      const details = requireElement(root(fixture), 'rm-choice-details', HTMLElement);
      expect(details.textContent).toContain('Database');
      expect(technology(fixture, 'Database').getAttribute('aria-expanded')).toBe('true');
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(requireElement(details, 'h3', HTMLElement));
      });
    });

    it('marks a technology as reviewed and counts it', async () => {
      const fixture = await openReview();

      await markAllReviewed(fixture);

      expect(root(fixture).textContent).toContain('2 of 2 reviewed');
      expect(root(fixture).querySelector('rm-blueprint-summary')?.textContent).toContain(
        'All reviewed',
      );
    });

    it('closes the open dialog with Escape and returns focus to its technology', async () => {
      const fixture = await openReview(
        blueprint([techChoice(), databaseChoice({ potentialGap: true })]),
      );
      await press(fixture, 'PostgreSQL');

      requireElement(root(fixture), 'rm-dialog dialog', HTMLDialogElement).dispatchEvent(
        new Event('cancel', { cancelable: true }),
      );
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-choice-details')).toBeNull();
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(technology(fixture, 'Database'));
      });
    });

    it('does not open the details dialog by itself on a wide screen', async () => {
      setViewport('column');
      const fixture = await openReview(
        blueprint([techChoice(), databaseChoice({ potentialGap: true })]),
      );

      expect(root(fixture).querySelector('rm-choice-details')).toBeNull();
    });
  });

  describe('swapping a technology', () => {
    async function swapDatabase(fixture: ComponentFixture<unknown>): Promise<void> {
      await press(fixture, 'Swap Database');
      const fields = Array.from(
        root(fixture).querySelectorAll('input[type="text"], input:not([type])'),
      );
      for (const [index, value] of ['MongoDB', 'MongoDB'].entries()) {
        const field = fields.at(index);
        if (!(field instanceof HTMLInputElement)) {
          throw new Error('The swap field is missing.');
        }
        field.value = value;
        field.dispatchEvent(new Event('input'));
      }
      await press(fixture, 'Save swap');
    }

    it('keeps the swap as a pending choice and returns focus to its technology', async () => {
      const fixture = await openReview();

      await swapDatabase(fixture);

      expect(root(fixture).querySelector('rm-swap-flow')).toBeNull();
      expect(technology(fixture, 'Database').textContent.trim()).toBe('MongoDB');
      expect(root(fixture).textContent).toContain('Swap pending');
      expect(root(fixture).querySelector('rm-blueprint-summary')?.textContent).toContain(
        '1 swap pending',
      );
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(technology(fixture, 'Database'));
      });
    });

    it('asks first before a Mandated technology is replaced', async () => {
      const fixture = await openReview();
      await press(fixture, 'Swap Hosting');
      const fields = Array.from(root(fixture).querySelectorAll<HTMLInputElement>('dialog input'));
      for (const field of fields.slice(0, 2)) {
        field.value = 'AWS';
        field.dispatchEvent(new Event('input'));
      }
      await press(fixture, 'Save swap');

      expect(store.swaps()).toEqual([]);
      expect(root(fixture).textContent).toContain('Replace Mandated technology Azure App Service?');

      await press(fixture, 'Replace Mandated choice');

      expect(store.swaps()).toEqual([
        { layer: 'Hosting', technology: 'AWS', skillName: 'AWS', mandatedSwapConfirmed: true },
      ]);
    });

    it('closes the question on Cancel and returns focus to the technology', async () => {
      const fixture = await openReview();
      await press(fixture, 'Swap Database');

      await press(fixture, 'Cancel');

      expect(root(fixture).querySelector('rm-swap-flow')).toBeNull();
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(technology(fixture, 'Database'));
      });
    });
  });

  describe('approving', () => {
    it('sends the decision at once when nothing is open', async () => {
      const fixture = await openReview();
      await markAllReviewed(fixture);

      await press(fixture, 'Approve blueprint');

      const request = http.expectOne(DECISION_URL);
      expect(request.request.body).toEqual({ swaps: [] });
      request.flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      const run = await vi.waitFor(() => http.expectOne(`${RUNS_URL}/${RUN_ID}`));
      run.flush(planningRun({ status: 'Running', stage: 'ApplyingDecision' }));
    });

    it('asks before approving with open items, and Keep reviewing opens the first one', async () => {
      const fixture = await openReview();

      await press(fixture, 'Approve blueprint');

      expect(root(fixture).textContent).toContain('Approve with open items?');
      expect(root(fixture).textContent).toContain('2 technologies not marked as reviewed');
      await press(fixture, 'Keep reviewing');

      expect(root(fixture).querySelector('rm-approve-open-items-dialog')).toBeNull();
      const heading = requireElement(root(fixture), 'rm-choice-details h3', HTMLElement);
      expect(heading.textContent).toBe('Hosting');
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(heading);
      });
    });

    it('moves focus to Approve when only swaps are open and the user keeps reviewing', async () => {
      const fixture = await openReview();
      await markAllReviewed(fixture);
      store.swapChoice({
        layer: 'Database',
        technology: 'MongoDB',
        skillName: 'MongoDB',
        mandatedSwapConfirmed: false,
      });
      await press(fixture, 'Approve blueprint');

      await press(fixture, 'Keep reviewing');

      expect(root(fixture).querySelector('rm-approve-open-items-dialog')).toBeNull();
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(buttonNamed(fixture, 'Approve blueprint'));
      });
    });

    it('sends the decision when approved anyway', async () => {
      const fixture = await openReview();
      await press(fixture, 'Approve blueprint');

      await press(fixture, 'Approve anyway');

      http.expectOne(DECISION_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await vi.waitFor(() => {
        expect(root(fixture).querySelector('[role="alert"]')).not.toBeNull();
      });
      expect(root(fixture).querySelector('rm-approve-open-items-dialog')).toBeNull();
    });

    it('returns focus to Approve when the question is cancelled with Escape', async () => {
      const fixture = await openReview();
      await press(fixture, 'Approve blueprint');

      requireElement(
        root(fixture),
        'rm-approve-open-items-dialog dialog',
        HTMLDialogElement,
      ).dispatchEvent(new Event('cancel', { cancelable: true }));
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-approve-open-items-dialog')).toBeNull();
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(buttonNamed(fixture, 'Approve blueprint'));
      });
    });
  });

  describe('while the decision is applied and after approval', () => {
    it('keeps the table and its controls but disabled, and says it is applying', async () => {
      await loadRun(planningRun({ status: 'Running', stage: 'ApplyingDecision' }));
      await loadBlueprint();
      const fixture = await open();

      expect(root(fixture).textContent).toContain('Applying your decision…');
      const boxes = Array.from(root(fixture).querySelectorAll<HTMLInputElement>('.check'));
      expect(boxes).toHaveLength(2);
      expect(boxes.every((box) => box.disabled)).toBe(true);
      expect(root(fixture).querySelector('rm-overflow-menu button:not(:disabled)')).toBeNull();
      expect(technology(fixture, 'Database').disabled).toBe(false);
      expect(
        requireElement(
          root(fixture),
          'rm-review-action-bar button[aria-busy="true"]',
          HTMLButtonElement,
        ).textContent,
      ).toContain('Applying…');
      expect(
        root(fixture).querySelector('rm-review-action-bar button[aria-busy="true"]'),
      ).not.toBeNull();
    });

    it('shows the approved blueprint read-only with a way to the plan', async () => {
      await loadRun(planningRun({ status: 'PlanReady', stage: 'AllocatingCapacity' }));
      await loadBlueprint(
        blueprint(undefined, { status: 'BlueprintApproved', approvedAt: '2026-03-04T10:00:00Z' }),
      );
      const fixture = await open();

      expect(root(fixture).querySelector('.check')).toBeNull();
      expect(root(fixture).querySelector('rm-blueprint-summary')?.textContent).toContain(
        'Approved on 4 Mar 2026',
      );
      const plan = requireElement(root(fixture), 'rm-action-bar a', HTMLAnchorElement);
      expect(plan.textContent.trim()).toBe('Go to the plan');
      expect(plan.getAttribute('href')).toBe(`/projects/${PROJECT_ID}/plan`);
      expect(buttonNamed(fixture, 'Start new run')).toBeTruthy();
      expect(root(fixture).querySelector('rm-review-action-bar')).toBeNull();
    });

    it('says an approval from before task planning has no tasks, and offers a new run', async () => {
      await loadRun(planningRun({ status: 'BlueprintApproved', stage: 'ApplyingDecision' }));
      await loadBlueprint(blueprint(undefined, { status: 'BlueprintApproved' }));
      const fixture = await open();

      expect(root(fixture).textContent).toContain('approved before task planning was available');
      expect(root(fixture).querySelector('rm-action-bar a')).toBeNull();
    });
  });

  describe('the architecture view', () => {
    it('shows one container per choice above the table', async () => {
      const fixture = await openReview();

      const containers = Array.from(
        root(fixture).querySelectorAll('rm-architecture-diagram button.node'),
      );
      expect(containers).toHaveLength(2);
    });

    it('titles the table with a count and labels its section by that heading', async () => {
      const fixture = await openReview();

      const heading = requireElement(root(fixture), '#technology-choices-heading', HTMLElement);
      expect(heading.textContent.trim()).toBe('Technology choices (2)');
      const section = requireElement(root(fixture), 'section.choices', HTMLElement);
      expect(section.getAttribute('aria-labelledby')).toBe('technology-choices-heading');
      expect(section.querySelector('rm-blueprint-table')).not.toBeNull();
    });

    it('highlights and focuses the row of a container, without opening the details dialog', async () => {
      vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(() => undefined);
      const fixture = await openReview();
      const panel = fixture.debugElement.injector.get(BlueprintPanelStore);

      const database = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-architecture-diagram button.node'),
      ).find((button) => button.getAttribute('aria-label')?.startsWith('Database') === true);
      expect(database).toBeDefined();
      database?.click();
      await fixture.whenStable();

      expect(panel.highlightedLayer()).toBe('Database');
      expect(panel.selectedLayer()).toBeNull();
      expect(requireElement(root(fixture), 'tr.is-selected', HTMLElement).textContent).toContain(
        'Database',
      );
      expect(document.activeElement).toBe(technology(fixture, 'Database'));
    });

    it('redraws a container when a swap is made', async () => {
      const fixture = await openReview();

      store.swapChoice({
        layer: 'Database',
        technology: 'MongoDB',
        skillName: 'MongoDB',
        mandatedSwapConfirmed: false,
      });
      await fixture.whenStable();

      const containers = Array.from(
        root(fixture).querySelectorAll('rm-architecture-diagram button.node'),
      );
      const database = containers.find(
        (button) => button.getAttribute('aria-label')?.startsWith('Database') === true,
      );
      expect(database?.textContent).toContain('MongoDB');
      expect(database?.getAttribute('aria-label')).toBe(
        'Database, MongoDB, Your choice, swap pending',
      );
    });

    it('lists a tooling choice beside the diagram and reveals its row when picked', async () => {
      vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(() => undefined);
      const choices = [techChoice(), databaseChoice()];
      const base = architectureOf(choices);
      const architecture: ArchitectureView = {
        ...base,
        nodes: base.nodes.map((node) =>
          node.layer === 'Database'
            ? { ...node, band: 'Delivery', deliveryGroup: 'Testing' }
            : node,
        ),
      };
      const fixture = await openReview(blueprint(choices, { architecture }));
      const panel = fixture.debugElement.injector.get(BlueprintPanelStore);

      expect(root(fixture).querySelectorAll('rm-architecture-diagram button.node')).toHaveLength(1);
      const tool = requireElement(
        root(fixture),
        'rm-architecture-tooling button.tool',
        HTMLButtonElement,
      );
      tool.click();
      await fixture.whenStable();

      expect(panel.highlightedLayer()).toBe('Database');
      expect(tool.getAttribute('aria-pressed')).toBe('true');
      expect(document.activeElement).toBe(technology(fixture, 'Database'));
    });
  });

  describe('giving feedback', () => {
    const DISCUSSION_URL = `${BLUEPRINT_URL}/discussion`;

    function reply(overrides: Record<string, unknown> = {}): Record<string, unknown> {
      return {
        answer: 'PostgreSQL fits your pool.',
        proposedChanges: [
          proposedChange({
            layer: 'Database',
            currentTechnology: 'PostgreSQL',
            technology: 'MongoDB',
            skillName: 'MongoDB',
            poolHolderCount: 0,
            originIfAccepted: 'Recommended',
            potentialGap: true,
          }),
        ],
        mandatedLayersLeftOut: ['Hosting'],
        remainingTurns: 7,
        maxMessageCharacters: 500,
        ...overrides,
      };
    }

    function dialog(fixture: ComponentFixture<unknown>): HTMLElement {
      return requireElement(root(fixture), 'rm-blueprint-discussion-dialog', HTMLElement);
    }

    function inDialog(fixture: ComponentFixture<unknown>, name: string): HTMLButtonElement {
      const found = Array.from(dialog(fixture).querySelectorAll('button')).find(
        (candidate) => candidate.getAttribute('aria-label') === name,
      );
      if (found === undefined) {
        throw new Error(`No button named ${name} in the dialog.`);
      }
      return found;
    }

    async function ask(fixture: ComponentFixture<unknown>, message: string): Promise<void> {
      await press(fixture, 'Give feedback');
      const box = requireElement(dialog(fixture), 'textarea', HTMLTextAreaElement);
      box.value = message;
      box.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    }

    async function send(
      fixture: ComponentFixture<unknown>,
      answer: Record<string, unknown>,
    ): Promise<void> {
      const form = requireElement(dialog(fixture), 'form', HTMLFormElement);
      form.dispatchEvent(new Event('submit', { cancelable: true }));
      const request = await vi.waitFor(() => http.expectOne(DISCUSSION_URL));
      request.flush(answer);
      await fixture.whenStable();
    }

    it('opens the discussion on Give feedback, and shows the answer and the change', async () => {
      const fixture = await openReview();

      await ask(fixture, 'Why PostgreSQL?');
      await send(fixture, reply());

      const text = dialog(fixture).textContent;
      expect(text).toContain('PostgreSQL fits your pool.');
      expect(text).toContain('0 people in the pool hold this skill');
      expect(text).toContain('Potential skill gap');
      expect(text).toContain('A change to Hosting was left out');
      expect(dialog(fixture).querySelectorAll('rm-blueprint-change-card')).toHaveLength(1);
    });

    it('shows the limits of the blueprint before the first message', async () => {
      const fixture = await openReview(
        blueprint(undefined, { discussionLimits: { maxTurns: 3, maxMessageCharacters: 300 } }),
      );

      await press(fixture, 'Give feedback');

      const box = requireElement(dialog(fixture), 'textarea', HTMLTextAreaElement);
      expect(box.maxLength).toBe(300);
      expect(dialog(fixture).textContent).toContain('Up to 300 characters.');
      expect(dialog(fixture).textContent).toContain('Up to 3 messages in this conversation.');
    });

    it('has no dialog and an unavailable Give feedback when the blueprint has no limits', async () => {
      const fixture = await openReview(blueprint(undefined, { discussionLimits: null }));
      const button = buttonNamed(fixture, 'Give feedback');

      button.click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-blueprint-discussion-dialog')).toBeNull();
      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(root(fixture).textContent).toContain(
        'Feedback is available while the blueprint waits for review.',
      );
    });

    it('removes the open dialog and leaves the page usable when the new blueprint has no limits', async () => {
      const fixture = await openReview();
      await press(fixture, 'Give feedback');
      expect(dialog(fixture).querySelector('dialog')?.open).toBe(true);

      await loadBlueprint(blueprint(undefined, { discussionLimits: null }));
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-blueprint-discussion-dialog')).toBeNull();
      expect(document.querySelector('dialog[open]')).toBeNull();
      expect(buttonNamed(fixture, 'Give feedback').getAttribute('aria-disabled')).toBe('true');
    });

    it('adds an ordinary pending swap on Accept and removes it on Undo', async () => {
      const fixture = await openReview();
      await ask(fixture, 'Why PostgreSQL?');
      await send(fixture, reply());

      inDialog(fixture, 'Accept MongoDB for Database').click();
      await fixture.whenStable();

      expect(store.swaps()).toHaveLength(1);
      expect(technology(fixture, 'Database').textContent.trim()).toBe('MongoDB');
      expect(root(fixture).querySelector('rm-blueprint-summary')?.textContent).toContain(
        '1 swap pending',
      );

      inDialog(fixture, 'Undo MongoDB for Database').click();
      await fixture.whenStable();

      expect(store.swaps()).toHaveLength(0);
      expect(technology(fixture, 'Database').textContent.trim()).toBe('PostgreSQL');
    });

    it('keeps the conversation when the dialog is closed and opened again', async () => {
      const fixture = await openReview();
      await ask(fixture, 'Why PostgreSQL?');
      await send(fixture, reply());

      await press(fixture, 'Close discussion');
      await press(fixture, 'Give feedback');

      expect(dialog(fixture).textContent).toContain('PostgreSQL fits your pool.');
      expect(dialog(fixture).textContent).toContain('You: Why PostgreSQL?');
    });

    it('says the model is not set up when the API has no LLM', async () => {
      const fixture = await openReview();
      await ask(fixture, 'Why PostgreSQL?');

      const form = requireElement(dialog(fixture), 'form', HTMLFormElement);
      form.dispatchEvent(new Event('submit', { cancelable: true }));
      const request = await vi.waitFor(() => http.expectOne(DISCUSSION_URL));
      request.flush(
        { code: 'BlueprintDiscussion.LlmNotConfigured' },
        { status: 503, statusText: 'Service Unavailable' },
      );
      await fixture.whenStable();

      expect(dialog(fixture).textContent).toContain('The AI model is not set up');
    });

    it('clears the conversation on Approve and uses the existing decision path', async () => {
      const fixture = await openReview();
      await ask(fixture, 'Why PostgreSQL?');
      await send(fixture, reply());
      await press(fixture, 'Close discussion');
      await markAllReviewed(fixture);

      await press(fixture, 'Approve blueprint');

      const request = http.expectOne(DECISION_URL);
      expect(request.request.body).toEqual({ swaps: [] });
      request.flush({ runId: RUN_ID }, { status: 202, statusText: 'Accepted' });
      const run = await vi.waitFor(() => http.expectOne(`${RUNS_URL}/${RUN_ID}`));
      run.flush(planningRun({ status: 'Running', stage: 'ApplyingDecision' }));
    });

    it('keeps the conversation when Approve fails', async () => {
      const fixture = await openReview();
      await ask(fixture, 'Why PostgreSQL?');
      await send(fixture, reply());
      await press(fixture, 'Close discussion');
      await markAllReviewed(fixture);

      await press(fixture, 'Approve blueprint');
      http.expectOne(DECISION_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await vi.waitFor(() => {
        expect(root(fixture).querySelector('[role="alert"]')).not.toBeNull();
      });
      await press(fixture, 'Give feedback');

      expect(dialog(fixture).textContent).toContain('You: Why PostgreSQL?');
      expect(dialog(fixture).textContent).toContain('PostgreSQL fits your pool.');
    });
  });

  it('shows the warnings of the run above the blueprint table', async () => {
    await loadRun(planningRun({ ...inReview, warnings: [planningWarning()] }));
    await loadBlueprint();
    const fixture = await open();

    expect(root(fixture).querySelector('ul[aria-label="Run warnings"]')?.textContent).toContain(
      'External documentation was unavailable',
    );
    expect(root(fixture).querySelector('rm-blueprint-table')).not.toBeNull();
  });

  it('can move focus to its heading', async () => {
    const fixture = await open();

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h2', HTMLElement));
  });

  describe('viewing the documents', () => {
    it('offers View documents only when a stored document exists, and stays on the blueprint', async () => {
      const without = await openReview();
      expect(root(without).querySelector('rm-view-documents-menu button')).toBeNull();
      without.destroy();

      TestBed.inject(DocumentRowsStore).replaceAll([
        rowFromDocument(storedDocument({ id: 'd1', fileName: 'scope.pdf' })),
      ]);
      const fixture = open();
      const opened = vi.spyOn(TestBed.inject(DocumentPreviewStore), 'open').mockResolvedValue();
      const page = await fixture;

      buttonNamed(page, 'View documents').click();
      await page.whenStable();
      requireElement(root(page), '[role="menuitem"]', HTMLButtonElement).click();

      expect(opened).toHaveBeenCalledWith({
        projectId: PROJECT_ID,
        documentId: 'd1',
        fileName: 'scope.pdf',
      });
      expect(root(page).querySelector('rm-blueprint-table')).not.toBeNull();
    });
  });

  describe('previewing a document', () => {
    it('returns focus to View documents and leaves the open technology as it was', async () => {
      setViewport('column');
      TestBed.inject(DocumentRowsStore).replaceAll([
        rowFromDocument(storedDocument({ id: 'd1', fileName: 'scope.txt' })),
      ]);
      const fixture = await openReview(
        blueprint([techChoice(), databaseChoice({ potentialGap: true })]),
      );
      const host = TestBed.createComponent(DocumentPreviewHostComponent);
      // Creating a fixture removes the earlier test roots from the page; put the page back beside it.
      document.body.append(root(fixture), host.nativeElement as HTMLElement);
      await press(fixture, 'PostgreSQL');
      const panel = fixture.debugElement.injector.get(BlueprintPanelStore);
      expect(panel.selectedLayer()).toBe('Database');
      const trigger = buttonNamed(fixture, 'View documents');
      trigger.focus();

      trigger.click();
      await fixture.whenStable();
      requireElement(root(fixture), '[role="menuitem"]', HTMLButtonElement).click();
      http.expectOne(`/api/projects/${PROJECT_ID}/documents/d1/preview`).flush({
        documentId: 'd1',
        fileName: 'scope.txt',
        kind: 'Text',
        word: null,
        text: { text: 'Hello', isTruncated: false },
      });
      await vi.waitFor(() => {
        host.detectChanges();
        expect(document.querySelector('rm-document-preview-dialog dialog[open]')).not.toBeNull();
        expect(document.querySelector('rm-text-preview')?.textContent).toContain('Hello');
      });
      requireElement(
        host.nativeElement as HTMLElement,
        'rm-document-preview-dialog [data-initial-focus]',
        HTMLButtonElement,
      ).click();
      host.detectChanges();
      await fixture.whenStable();

      expect(document.querySelector('rm-document-preview-dialog dialog[open]')).toBeNull();
      await vi.waitFor(() => {
        expect(document.activeElement).toBe(trigger);
      });
      expect(panel.selectedLayer()).toBe('Database');
      expect(technology(fixture, 'Database').getAttribute('aria-expanded')).toBe('true');
    });
  });

  describe('starting a new run', () => {
    async function openApprovedTeamsRun(): Promise<ComponentFixture<BlueprintTabPageComponent>> {
      await loadRun(
        planningRun({
          status: 'PlanReady',
          stage: 'AllocatingCapacity',
          scope: {
            mode: 'Teams',
            teamIds: ['team-payments', 'team-deleted'],
            teamNames: ['Payments', 'Deleted team'],
          },
        }),
      );
      await loadBlueprint(
        blueprint(undefined, { status: 'BlueprintApproved', approvedAt: '2026-03-04T10:00:00Z' }),
      );
      return open();
    }

    async function openDialog(): Promise<ComponentFixture<BlueprintTabPageComponent>> {
      const fixture = await openApprovedTeamsRun();
      buttonNamed(fixture, 'Start new run').click();
      http.expectOne(TEAMS_URL).flush([
        { id: 'team-payments', name: 'Payments', memberCount: 3 },
        { id: 'team-mobile', name: 'Mobile', memberCount: 2 },
      ]);
      await fixture.whenStable();
      return fixture;
    }

    function dialogButton(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
      const found = Array.from(
        root(fixture).querySelectorAll<HTMLButtonElement>('rm-planning-scope-dialog button'),
      ).find((candidate) => candidate.textContent.trim() === label);
      if (found === undefined) {
        throw new Error(`No dialog button "${label}".`);
      }
      return found;
    }

    it('asks for the scope, starting from the scope of the latest run, and sends nothing yet', async () => {
      const fixture = await openDialog();

      const checked = Array.from(
        root(fixture).querySelectorAll<HTMLInputElement>('dialog input:checked'),
      ).map((input) => root(fixture).querySelector(`label[for="${input.id}"]`)?.textContent.trim());
      expect(checked).toEqual(['Teams', expect.stringContaining('Payments')]);
    });

    it('starts nothing when the dialog is cancelled', async () => {
      const fixture = await openDialog();

      dialogButton(fixture, 'Cancel').click();
      await fixture.whenStable();

      expect(root(fixture).querySelector('rm-planning-scope-dialog')).toBeNull();
    });

    it('starts the run with the confirmed scope', async () => {
      const fixture = await openDialog();

      dialogButton(fixture, 'Start planning').click();

      const post = http.expectOne({ method: 'POST', url: RUNS_URL });
      expect(post.request.body).toEqual({ mode: 'Teams', teamIds: ['team-payments'] });
      post.flush(null, { status: 500, statusText: 'Error' });
      await fixture.whenStable();
    });
  });
});
