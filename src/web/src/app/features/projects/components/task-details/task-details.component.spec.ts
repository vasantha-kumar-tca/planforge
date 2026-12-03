import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { planVersion } from '../../testing/planning.testing';
import { toTaskRows } from '../../data-access/task-row-view';
import { TaskDetailsComponent } from './task-details.component';

describe('TaskDetailsComponent', () => {
  async function render(index: number): Promise<ComponentFixture<TaskDetailsComponent>> {
    const fixture = TestBed.createComponent(TaskDetailsComponent);
    fixture.componentRef.setInput('task', toTaskRows(planVersion().tasks)[index]);
    document.body.append(fixture.nativeElement as HTMLElement);
    await fixture.whenStable();
    return fixture;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function facts(fixture: ComponentFixture<TaskDetailsComponent>): Map<string, string> {
    const root = fixture.nativeElement as HTMLElement;
    const terms = Array.from(root.querySelectorAll('dt')).map((term) => term.textContent.trim());
    const details = Array.from(root.querySelectorAll('dd')).map((detail) => {
      const items = Array.from(detail.querySelectorAll('li'));
      return items.length === 0
        ? detail.textContent.trim()
        : items.map((item) => item.textContent.trim()).join(' ');
    });
    return new Map(terms.map((term, index) => [term, details[index]]));
  }

  it('names the task in a heading and lists its facts', async () => {
    const fixture = await render(1);

    expect((fixture.nativeElement as HTMLElement).querySelector('h3')?.textContent).toBe(
      'T2 Build the API',
    );
    const listed = facts(fixture);
    listed.delete('Pinned to');
    expect(listed).toEqual(
      new Map([
        ['Layer', 'Backend'],
        ['Skill', 'C#, Level 3+'],
        ['Hours', '20 h'],
        ['Assignees', 'Anna Berg 12 h Ben Cole 8 h'],
        ['Depends on', 'T1 Set up the database'],
      ]),
    );
  });

  it('says a task is not pinned, and explains what a pin does', async () => {
    expect(facts(await render(1)).get('Pinned to')).toContain('Not pinned');
  });

  it('says that a task without dependencies depends on none', async () => {
    expect(facts(await render(0)).get('Depends on')).toBe('None');
  });

  it('says why a task has nobody', async () => {
    const fixture = await render(2);

    expect(facts(fixture).get('Assignees')).toBe('None');
    expect(facts(fixture).get('Unassigned because')).toBe('No qualified person in the pool');
  });

  it('moves focus to the heading', async () => {
    const fixture = await render(0);

    fixture.componentInstance.focusHeading();

    expect(document.activeElement?.tagName).toBe('H3');
  });
});
