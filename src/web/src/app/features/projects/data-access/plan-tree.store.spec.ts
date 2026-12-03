import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { planVersion, VERSION_ID } from '../testing/planning.testing';
import { PROJECT_ID } from '../testing/projects.testing';
import { type PlanFilterQuery } from '../models/plan.model';
import { DocumentAnnouncer } from './document-announcer.store';
import { PlanTreeStore } from './plan-tree.store';
import { PlanStore } from './plan.store';

const VERSION_URL = `/api/projects/${PROJECT_ID}/plan-versions/${VERSION_ID}`;

describe('PlanTreeStore', () => {
  let tree: PlanTreeStore;
  let plan: PlanStore;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        PlanStore,
        PlanTreeStore,
        DocumentAnnouncer,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    tree = TestBed.inject(PlanTreeStore);
    plan = TestBed.inject(PlanStore);
    http = TestBed.inject(HttpTestingController);
    const loading = plan.loadLatest(PROJECT_ID);
    http.expectOne(`/api/projects/${PROJECT_ID}/plan-versions/latest`).flush(planVersion());
    await loading;
  });

  afterEach(() => {
    http.verify();
  });

  function keys(): string[] {
    return tree.rows().map((row) => row.key);
  }

  /** Shows the plan for the filters; the API's answer is the same tree, as the stores only read it. */
  async function filterBy(query: PlanFilterQuery, url: string): Promise<void> {
    const filtering = plan.applyFilter(query);
    http.expectOne(`${VERSION_URL}${url}`).flush(planVersion());
    await filtering;
  }

  async function clearFilters(): Promise<void> {
    const clearing = plan.clearFilters();
    http.expectOne(VERSION_URL).flush(planVersion());
    await clearing;
  }

  describe('without filters', () => {
    it('opens the epics and closes the stories', () => {
      expect(keys()).toEqual(['E1', 'S1.1', 'S1.2', 'E2', 'S2.1']);
      expect(tree.rows().map((row) => row.expanded)).toEqual([true, false, false, true, false]);
    });

    it('opens a closed story and closes it again', () => {
      tree.toggle('S1.1');
      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'E2', 'S2.1']);

      tree.toggle('S1.1');
      expect(keys()).toEqual(['E1', 'S1.1', 'S1.2', 'E2', 'S2.1']);
    });

    it('closes an open epic and hides everything below it', () => {
      tree.toggle('E1');

      expect(keys()).toEqual(['E1', 'E2', 'S2.1']);
    });

    it('ignores a toggle of a task or of a key the plan does not have', () => {
      tree.expandAll();
      const before = keys();

      tree.toggle('T1');
      tree.toggle('Nothing');

      expect(keys()).toEqual(before);
    });

    it('expands every epic and story', () => {
      tree.expandAll();

      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'T2', 'E2', 'S2.1', 'T3']);
    });

    it('collapses every epic and keeps the stories as they were for when an epic opens again', () => {
      tree.toggle('S1.1');

      tree.collapseAll();
      expect(keys()).toEqual(['E1', 'E2']);

      tree.toggle('E1');
      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'E2']);
    });

    it('opens the story and the epic above a task', () => {
      tree.collapseAll();

      tree.reveal('T3');

      expect(keys()).toEqual(['E1', 'E2', 'S2.1', 'T3']);
    });

    it('opens the epic above a story, without opening the story', () => {
      tree.collapseAll();

      tree.reveal('S1.2');

      expect(keys()).toEqual(['E1', 'S1.1', 'S1.2', 'E2']);
    });

    it('changes nothing for a key the plan does not have', () => {
      tree.collapseAll();

      tree.reveal('T999');

      expect(keys()).toEqual(['E1', 'E2']);
    });

    it('looks the epics and the stories up by id', () => {
      expect(tree.epicsById().get('E2')?.title).toBe('Dashboard');
      expect(tree.storiesById().get('S1.2')?.epic.epicId).toBe('E1');
      expect(tree.storiesById().get('T1')).toBeUndefined();
    });
  });

  describe('with filters', () => {
    it('opens every row of the result so each match is visible', async () => {
      await filterBy({ layer: 'Backend' }, '?layer=Backend');

      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'T2', 'E2', 'S2.1', 'T3']);
    });

    it('keeps the choice made while the filters are on apart from the unfiltered one', async () => {
      tree.toggle('S1.1');
      await filterBy({ layer: 'Backend' }, '?layer=Backend');

      tree.collapseAll();
      expect(keys()).toEqual(['E1', 'E2']);

      await clearFilters();
      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'E2', 'S2.1']);
    });

    it('forgets the choices made for other filters', async () => {
      await filterBy({ layer: 'Backend' }, '?layer=Backend');
      tree.collapseAll();

      await filterBy({ layer: 'Frontend' }, '?layer=Frontend');

      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'T2', 'E2', 'S2.1', 'T3']);
    });

    it('reveals a row inside the filtered expansion', async () => {
      await filterBy({ layer: 'Backend' }, '?layer=Backend');
      tree.collapseAll();

      tree.reveal('T2');

      expect(keys()).toEqual(['E1', 'S1.1', 'T1', 'S1.2', 'T2', 'E2']);
    });
  });
});
