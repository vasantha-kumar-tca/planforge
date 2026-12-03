import { TestBed } from '@angular/core/testing';
import { toStoryDetails } from '../../data-access/plan-node-details';
import { toTaskRows } from '../../data-access/task-row-view';
import { planVersion } from '../../testing/planning.testing';
import { StoryDetailsComponent } from './story-details.component';

describe('StoryDetailsComponent', () => {
  async function render(): Promise<{ root: HTMLElement; requested: string[] }> {
    const plan = planVersion();
    const epic = plan.epics[0];
    const tasks = new Map(toTaskRows(plan.tasks).map((task) => [task.taskId, task]));
    const fixture = TestBed.createComponent(StoryDetailsComponent);
    fixture.componentRef.setInput('story', toStoryDetails(epic.stories[1], epic, tasks));
    const requested: string[] = [];
    fixture.componentInstance.taskRequested.subscribe((id) => requested.push(id));
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
    return { root, requested };
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('names the owner with the reason and has no epic link', async () => {
    const { root } = await render();
    const text = root.textContent.replace(/\s+/g, ' ');

    expect(text).toContain('Anna Berg');
    expect(text).toContain('Owns the story: most assigned hours in it.');
    expect(root.querySelector('dl button')).toBeNull();
  });

  it('lists its tasks in a table and asks for one on click', async () => {
    const { root, requested } = await render();

    root.querySelector<HTMLButtonElement>('tbody button')?.click();

    expect(root.querySelectorAll('tbody tr').length).toBeGreaterThan(0);
    expect(requested).toHaveLength(1);
  });
});
