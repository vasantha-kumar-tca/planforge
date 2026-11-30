import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { DocumentAnnouncer } from '../../data-access/document-announcer.store';
import { ProjectFormStore } from '../../data-access/project-form.store';
import { ProjectsStore } from '../../data-access/projects.store';
import {
  projectCreatedMessage,
  projectDeletedMessage,
  projectSavedMessage,
} from '../../data-access/projects-messages';
import { detail, PROJECT_ID, rules, summary } from '../../testing/projects.testing';
import { ProjectsPageComponent } from './projects-page.component';

const SERVER_ERROR = { status: 500, statusText: 'Error' };

describe('ProjectsPageComponent', () => {
  let fixture: ComponentFixture<ProjectsPageComponent>;
  let http: HttpTestingController;
  let root: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        ProjectsStore,
        ProjectFormStore,
        DocumentAnnouncer,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    document.body.replaceChildren();
  });

  /** Lets the stores' promises finish (a few microtask hops), then the view update. */
  async function settle(): Promise<void> {
    for (let hop = 0; hop < 10; hop++) {
      await Promise.resolve();
    }
    await fixture.whenStable();
  }

  async function open(projects: ReturnType<typeof summary>[] | 'fail'): Promise<void> {
    fixture = TestBed.createComponent(ProjectsPageComponent);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    fixture.detectChanges();
    http.expectOne('/api/projects/rules').flush(rules);
    const list = http.expectOne('/api/projects');
    if (projects === 'fail') {
      list.flush(null, SERVER_ERROR);
    } else {
      list.flush(projects);
    }
    await settle();
  }

  function button(label: string): HTMLButtonElement {
    const match = Array.from(root.querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent.trim() === label || candidate.getAttribute('aria-label') === label,
    );
    if (match === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return match;
  }

  async function click(label: string): Promise<void> {
    button(label).click();
    await settle();
  }

  function dialogButton(label: string): HTMLButtonElement {
    const match = Array.from(root.querySelectorAll<HTMLButtonElement>('footer button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (match === undefined) {
      throw new Error(`No dialog button "${label}".`);
    }
    return match;
  }

  it('shows a loading state until the projects arrive', async () => {
    fixture = TestBed.createComponent(ProjectsPageComponent);
    root = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();

    expect(root.textContent).toContain('Loading your projects…');

    http.expectOne('/api/projects/rules').flush(rules);
    http.expectOne('/api/projects').flush([]);
    await settle();
    expect(root.textContent).not.toContain('Loading your projects…');
  });

  it('offers a first project when there are none', async () => {
    await open([]);

    expect(root.textContent).toContain('No projects yet');
    expect(root.querySelector('rm-project-list')).toBeNull();
  });

  it('lists the projects with a count', async () => {
    await open([summary({ id: 'a', name: 'Alpha' }), summary({ id: 'b', name: 'Beta' })]);

    expect(root.textContent).toContain('2 projects');
    expect(root.querySelectorAll('rm-project-list li')).toHaveLength(2);
  });

  it('puts the list in a fit panel named by a hidden Your projects heading', async () => {
    await open([summary({ id: 'a', name: 'Alpha' })]);

    const panel = root.querySelector('rm-fit-panel');

    expect(panel?.querySelector('.header h2#projects-heading')?.textContent.trim()).toBe(
      'Your projects',
    );
    expect(panel?.querySelector('rm-project-list')).not.toBeNull();
  });

  it('shows no panel for the empty state', async () => {
    await open([]);

    expect(root.querySelector('rm-fit-panel')).toBeNull();
  });

  it('explains a failed load and loads again on Retry', async () => {
    await open('fail');
    expect(root.textContent).toContain('Could not load your projects');

    await click('Try again');
    http.expectOne('/api/projects').flush([summary()]);
    await settle();

    expect(root.textContent).toContain('Payments revamp');
  });

  describe('creating', () => {
    it('opens the dialog from the empty state and returns focus on Cancel', async () => {
      await open([]);

      await click('Create project');
      expect(root.querySelector('rm-project-form')).not.toBeNull();

      await click('Cancel');

      expect(root.querySelector('rm-project-form')).toBeNull();
      expect(document.activeElement?.textContent.trim()).toBe('Create project');
    });

    it('saves, announces and opens the new project', async () => {
      await open([]);
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      await click('Create project');

      const nameField = requireElement(
        root,
        'rm-project-form input[type="text"]',
        HTMLInputElement,
      );
      const durationField = requireElement(
        root,
        'rm-project-form input[inputmode]',
        HTMLInputElement,
      );
      nameField.value = 'Payments revamp';
      nameField.dispatchEvent(new Event('input'));
      durationField.value = '12';
      durationField.dispatchEvent(new Event('input'));
      await settle();
      dialogButton('Create project').click();
      const request = http.expectOne('/api/projects');
      expect(request.request.method).toBe('POST');
      request.flush(detail([], { id: PROJECT_ID }));
      await settle();

      expect(navigate).toHaveBeenCalledWith(['/projects', PROJECT_ID]);
      expect(TestBed.inject(DocumentAnnouncer).message()).toBe(
        projectCreatedMessage('Payments revamp'),
      );
    });

    it('keeps the dialog open and shows the API message when the save is rejected', async () => {
      await open([]);
      await click('Create project');

      dialogButton('Create project').click();
      http
        .expectOne('/api/projects')
        .flush(
          { title: 'Invalid', status: 400, errors: { name: ['Enter a project name.'] } },
          { status: 400, statusText: 'Bad Request' },
        );
      await settle();

      expect(root.querySelector('rm-project-form')).not.toBeNull();
      expect(root.textContent).toContain('Enter a project name.');
    });
  });

  describe('deleting', () => {
    it('asks first, naming the project and what goes with it', async () => {
      await open([summary({ name: 'Alpha', documentCount: 2 })]);

      await click('Delete Alpha');

      expect(root.textContent).toContain('Delete Alpha?');
      expect(root.textContent).toContain('its 2 requirements documents');
    });

    it('removes the project and announces it when confirmed', async () => {
      await open([summary({ name: 'Alpha' })]);
      await click('Delete Alpha');

      dialogButton('Delete').click();
      http
        .expectOne(`/api/projects/${PROJECT_ID}`)
        .flush(null, { status: 204, statusText: 'No Content' });
      await settle();

      expect(root.textContent).toContain('No projects yet');
      expect(root.textContent).toContain(projectDeletedMessage('Alpha'));
    });

    it('keeps the dialog and the project when the delete fails', async () => {
      await open([summary({ name: 'Alpha' })]);
      await click('Delete Alpha');

      dialogButton('Delete').click();
      http.expectOne(`/api/projects/${PROJECT_ID}`).flush(null, SERVER_ERROR);
      await settle();

      expect(root.textContent).toContain('Delete Alpha?');
      expect(root.querySelectorAll('rm-project-list li')).toHaveLength(1);
    });

    it('returns focus to the row Delete button on Cancel', async () => {
      await open([summary({ name: 'Alpha' })]);
      await click('Delete Alpha');

      dialogButton('Cancel').click();
      await settle();

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Delete Alpha');
    });
  });

  it('edits a project in place', async () => {
    await open([summary({ name: 'Alpha', durationWeeks: 4 })]);
    await click('Edit Alpha');
    expect(root.textContent).toContain('Edit Alpha');

    dialogButton('Save').click();
    const request = http.expectOne(`/api/projects/${PROJECT_ID}`);
    expect(request.request.method).toBe('PUT');
    request.flush(detail([], { name: 'Alpha', durationWeeks: 4 }));
    await settle();

    expect(root.querySelector('rm-project-form')).toBeNull();
    expect(root.textContent).toContain(projectSavedMessage('Alpha'));
  });
});
