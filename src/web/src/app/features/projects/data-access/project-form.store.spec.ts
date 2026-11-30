import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { detail, PROJECT_ID, rules } from '../testing/projects.testing';
import { ProjectFormStore } from './project-form.store';
import {
  PROJECT_SAVE_UNREACHABLE_MESSAGE,
  PROJECT_SAVE_UNREADABLE_MESSAGE,
} from './projects-messages';

const DRAFT = { name: 'Payments revamp', durationWeeks: 12 };
const BAD_REQUEST = { status: 400, statusText: 'Bad Request' };
const SERVER_ERROR = { status: 500, statusText: 'Error' };

describe('ProjectFormStore', () => {
  let store: ProjectFormStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [ProjectFormStore, provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(ProjectFormStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  async function failCreateWith(body: object | null, status: typeof BAD_REQUEST): Promise<void> {
    const saving = store.createProject(DRAFT);
    http.expectOne('/api/projects').flush(body, status);
    await saving;
  }

  it('loads the API limits', async () => {
    const loading = store.loadRules();
    http.expectOne('/api/projects/rules').flush(rules);

    expect(await loading).toBe(true);
    expect(store.rules()).toEqual(rules);
  });

  it('works without limits when they cannot be loaded', async () => {
    const loading = store.loadRules();
    http.expectOne('/api/projects/rules').flush(null, SERVER_ERROR);

    expect(await loading).toBe(false);
    expect(store.rules()).toBeNull();
  });

  it('creates a project and returns it', async () => {
    const saving = store.createProject(DRAFT);
    expect(store.isSaving()).toBe(true);
    const request = http.expectOne('/api/projects');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(DRAFT);
    request.flush(detail());

    expect((await saving)?.id).toBe(PROJECT_ID);
    expect(store.isSaving()).toBe(false);
  });

  it('updates a project with PUT', async () => {
    const saving = store.updateProject(PROJECT_ID, DRAFT);
    const request = http.expectOne(`/api/projects/${PROJECT_ID}`);
    expect(request.request.method).toBe('PUT');
    request.flush(detail());

    expect(await saving).not.toBeNull();
  });

  it('keeps the API field errors when a save is rejected', async () => {
    await failCreateWith(
      { title: 'Invalid', status: 400, errors: { name: ['Name is taken.'] } },
      BAD_REQUEST,
    );

    expect(store.fieldErrors()).toEqual({ name: ['Name is taken.'] });
    expect(store.formError()).toBeNull();
  });

  it('shows the unreadable message for a 400 without field errors', async () => {
    await failCreateWith(null, BAD_REQUEST);

    expect(store.formError()).toBe(PROJECT_SAVE_UNREADABLE_MESSAGE);
  });

  it('shows the unreachable message when the server fails', async () => {
    await failCreateWith(null, SERVER_ERROR);

    expect(store.formError()).toBe(PROJECT_SAVE_UNREACHABLE_MESSAGE);
  });

  it('knows the project is gone after a 404 on edit', async () => {
    const saving = store.updateProject(PROJECT_ID, DRAFT);
    http
      .expectOne(`/api/projects/${PROJECT_ID}`)
      .flush(null, { status: 404, statusText: 'Not Found' });
    await saving;

    expect(store.isProjectGone()).toBe(true);
  });

  it('forgets the errors of the last save', async () => {
    await failCreateWith(null, SERVER_ERROR);

    store.clearSaveErrors();

    expect(store.formError()).toBeNull();
    expect(store.fieldErrors()).toEqual({});
  });

  it('forgets the error of one field only', async () => {
    await failCreateWith(
      {
        title: 'Invalid',
        status: 400,
        errors: { name: ['Bad name.'], durationWeeks: ['Bad duration.'] },
      },
      BAD_REQUEST,
    );

    store.clearFieldError('name');

    expect(store.fieldErrors()).toEqual({ durationWeeks: ['Bad duration.'] });
  });
});
