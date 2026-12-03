import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { planVersion } from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanCommentaryStore } from './plan-commentary.store';
import { PlanSelectionStore } from './plan-selection.store';
import { PlanTreeStore } from './plan-tree.store';
import { PlanStore } from './plan.store';

describe('PlanSelectionStore', () => {
  let store: PlanSelectionStore;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanCommentaryStore,
        PlanTreeStore,
        PlanSelectionStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    store = TestBed.inject(PlanSelectionStore);
    const loading = TestBed.inject(PlanStore).loadLatest(PROJECT_ID);
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/projects/${PROJECT_ID}/plan-versions/latest`)
      .flush(planVersion());
    await loading;
  });

  it('has nothing open at first', () => {
    expect(store.selection()).toBeNull();
    expect(store.selectedKey()).toBeNull();
  });

  it('opens an epic, a story or a task by its id and names the panel after it', () => {
    store.open('E1');
    expect(store.selection()?.kind).toBe('epic');
    store.open('S1.2');
    expect(store.selection()?.kind).toBe('story');
    store.open('T2');
    expect(store.selection()?.kind).toBe('task');
    expect(store.panelHeading()).toBe('Task details');
  });

  it('reads as nothing open once the plan no longer has the node, and closes', () => {
    store.open('T999');

    expect(store.selection()).toBeNull();
    expect(store.selectedKey()).toBe('T999');

    store.close();

    expect(store.selectedKey()).toBeNull();
  });

  it('gives the task row with its story and epic', () => {
    expect(store.taskRow('T2')?.storyId).toBe('S1.2');
    expect(store.taskRow('nope')).toBeUndefined();
  });
});
