import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type ProjectSummary } from '../models/project.model';
import { detail, PROJECT_ID, summary } from '../testing/projects.testing';
import {
  projectAlreadyDeletedMessage,
  projectDeleteFailedMessage,
  projectDeletedMessage,
  projectSavedMessage,
} from './projects-messages';
import { ProjectsStore } from './projects.store';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const NOT_FOUND = { status: 404, statusText: 'Not Found' };
const SERVER_ERROR = { status: 500, statusText: 'Error' };

describe('ProjectsStore', () => {
  let store: ProjectsStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [ProjectsStore, provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(ProjectsStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  async function loadWith(...projects: ProjectSummary[]): Promise<void> {
    const loading = store.loadProjects();
    http.expectOne('/api/projects').flush(projects);
    await loading;
  }

  it('loads the projects in the API order', async () => {
    await loadWith(summary({ id: 'b', name: 'B' }), summary({ id: 'a', name: 'A' }));

    expect(store.loadStatus()).toBe('loaded');
    expect(store.projects().map((project) => project.id)).toEqual(['b', 'a']);
    expect(store.projectCount()).toBe(2);
  });

  it('is loading while the request is open', () => {
    void store.loadProjects();

    expect(store.loadStatus()).toBe('loading');
    http.expectOne('/api/projects').flush([]);
  });

  it('reports a failed load', async () => {
    const loading = store.loadProjects();
    http.expectOne('/api/projects').flush(null, SERVER_ERROR);
    await loading;

    expect(store.loadStatus()).toBe('failed');
  });

  it('shows a saved project in place and announces it', async () => {
    await loadWith(summary({ id: 'a' }), summary({ id: 'b', name: 'B' }));

    store.applySaved(detail([], { id: 'b', name: 'Renamed', durationWeeks: 20 }));

    expect(store.projects().map((project) => project.name)).toEqual(['Payments revamp', 'Renamed']);
    expect(store.projects().at(1)?.durationWeeks).toBe(20);
    expect(store.statusMessage()).toBe(projectSavedMessage('Renamed'));
  });

  it('removes a deleted project and announces it', async () => {
    await loadWith(summary());

    const deleting = store.deleteProject(PROJECT_ID);
    expect(store.isDeleting()).toBe(true);
    http.expectOne(`/api/projects/${PROJECT_ID}`).flush(null, NO_CONTENT);

    expect(await deleting).toBe('deleted');
    expect(store.projects()).toEqual([]);
    expect(store.statusMessage()).toBe(projectDeletedMessage('Payments revamp'));
    expect(store.isDeleting()).toBe(false);
  });

  it('reloads the list when the project was already deleted', async () => {
    await loadWith(summary());

    const deleting = store.deleteProject(PROJECT_ID);
    http.expectOne(`/api/projects/${PROJECT_ID}`).flush(null, NOT_FOUND);
    await vi.waitFor(() => {
      http.expectOne('/api/projects').flush([]);
    });

    expect(await deleting).toBe('alreadyGone');
    expect(store.projects()).toEqual([]);
    expect(store.statusMessage()).toBe(projectAlreadyDeletedMessage('Payments revamp'));
  });

  it('keeps the project and says so when the delete fails', async () => {
    await loadWith(summary());

    const deleting = store.deleteProject(PROJECT_ID);
    http.expectOne(`/api/projects/${PROJECT_ID}`).flush(null, SERVER_ERROR);

    expect(await deleting).toBe('failed');
    expect(store.projects()).toHaveLength(1);
    expect(store.deleteError()).toBe(projectDeleteFailedMessage('Payments revamp'));

    store.clearDeleteError();
    expect(store.deleteError()).toBeNull();
  });

  it('treats an unknown project as already gone without a request', async () => {
    expect(await store.deleteProject('missing')).toBe('alreadyGone');
  });

  it('clears the status message', async () => {
    await loadWith(summary());
    store.applySaved(detail());

    store.clearStatusMessage();

    expect(store.statusMessage()).toBeNull();
  });
});
