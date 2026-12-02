import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ProjectSummary } from '../../models/project.model';
import { summary } from '../../testing/projects.testing';
import { ProjectTableComponent } from './project-table.component';

describe('ProjectTableComponent', () => {
  interface Rendered {
    readonly fixture: ComponentFixture<ProjectTableComponent>;
    readonly root: HTMLElement;
  }

  async function render(...projects: ProjectSummary[]): Promise<Rendered> {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(ProjectTableComponent);
    fixture.componentRef.setInput('projects', projects);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    return { fixture, root };
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('is a table named Projects with Name, Details, Weeks, Documents, Updated and Actions column headers', async () => {
    const { root } = await render(summary());

    const headers = Array.from(root.querySelectorAll('thead th')).map((header) =>
      header.textContent.trim(),
    );

    expect(root.querySelector('caption')?.textContent.trim()).toBe('Projects');
    expect(headers).toEqual(['Name', 'Details', 'Weeks', 'Documents', 'Updated', 'Actions']);
  });

  it('has a column header for every cell of a row, so the narrow Details cell is announced under its own', async () => {
    const { root } = await render(summary());

    const classesOf = (cells: NodeListOf<Element>): (string | undefined)[] =>
      Array.from(cells).map((cell) => cell.className.split(' ')[0]);

    const headers = classesOf(root.querySelectorAll('thead th'));
    const cells = classesOf(root.querySelectorAll('tbody tr:first-child > *'));

    expect(headers).toHaveLength(cells.length);
    expect(headers.indexOf('facts')).toBe(cells.indexOf('facts'));
    expect(headers.indexOf('weeks')).toBe(cells.indexOf('weeks'));
  });

  it('lists the projects in the order given, each name a link to its page', async () => {
    const { root } = await render(
      summary({ id: 'b', name: 'Beta' }),
      summary({ id: 'a', name: 'Alpha' }),
    );

    const links = Array.from(root.querySelectorAll('tbody th a'));

    expect(links.map((link) => link.textContent)).toEqual(['Beta', 'Alpha']);
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/projects/b', '/projects/a']);
  });

  it('shows weeks, documents and the update date in their columns', async () => {
    const { root } = await render(
      summary({ durationWeeks: 12, documentCount: 2, updatedAt: '2026-11-28T10:00:00Z' }),
    );

    const cellText = (cellClass: string): string | undefined =>
      root.querySelector(`tbody td.${cellClass}`)?.textContent.trim();

    expect(cellText('weeks')).toBe('12');
    expect(cellText('documents')).toBe('2');
    expect(cellText('updated')).toBe('28 Nov 2026');
  });

  it.each([
    [1, 0, '1 week · No documents'],
    [12, 1, '12 weeks · 1 document'],
    [4, 3, '4 weeks · 3 documents'],
  ])('summarises %s weeks and %s documents for narrow rows', async (weeks, documents, facts) => {
    const { root } = await render(summary({ durationWeeks: weeks, documentCount: documents }));

    expect(root.querySelector('td.facts')?.textContent.trim()).toBe(facts);
  });

  it('names the project on each icon button', async () => {
    const { root } = await render(summary({ name: 'Alpha' }));

    const labels = Array.from(root.querySelectorAll('button')).map((button) =>
      button.getAttribute('aria-label'),
    );

    expect(labels).toEqual(['Edit project Alpha', 'Delete project Alpha']);
  });

  it('marks the selected project row', async () => {
    const { fixture, root } = await render(summary({ id: 'a' }), summary({ id: 'b' }));

    fixture.componentRef.setInput('selectedId', 'b');
    await fixture.whenStable();

    const selected = Array.from(root.querySelectorAll('tbody tr.is-selected'));
    expect(selected).toHaveLength(1);
    expect(selected[0]?.querySelector('a')?.getAttribute('href')).toBe('/projects/b');
  });

  it('asks to edit or delete by project id', async () => {
    const { fixture, root } = await render(summary({ id: 'p1' }));
    const edit = vi.fn();
    const remove = vi.fn();
    fixture.componentInstance.edit.subscribe(edit);
    fixture.componentInstance.delete.subscribe(remove);

    requireElement(root, 'button[data-action="edit"]', HTMLButtonElement).click();
    requireElement(root, 'button[data-action="delete"]', HTMLButtonElement).click();

    expect(edit).toHaveBeenCalledWith('p1');
    expect(remove).toHaveBeenCalledWith('p1');
  });

  it('moves focus to a row control found by project id', async () => {
    const { fixture, root } = await render(summary({ id: 'a' }), summary({ id: 'b' }));

    fixture.componentInstance.focusAction('b', 'delete');
    expect(document.activeElement).toBe(
      requireElement(root, 'button[data-action="delete"][data-project-id="b"]', HTMLButtonElement),
    );

    fixture.componentInstance.focusAction('a', 'open');
    expect(document.activeElement).toBe(
      requireElement(root, 'a[data-project-id="a"]', HTMLAnchorElement),
    );
  });
});
