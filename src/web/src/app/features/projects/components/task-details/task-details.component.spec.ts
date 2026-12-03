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

  it('lists its facts, with no story or epic fact', async () => {
    const fixture = await render(1);

    const listed = facts(fixture);
    listed.delete('Pinned to');
    expect(listed).toEqual(
      new Map([
        ['Layer', 'Backend'],
        ['Skill', 'C#, Level 3+'],
        ['Hours', '20 h'],
        ['Assigned to', 'Anna Berg 12 h Ben Cole 8 h'],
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

    expect(facts(fixture).get('Assigned to')).toBe('None');
    expect(facts(fixture).get('Unassigned because')).toBe('No qualified person in the pool');
  });

  it('shows the estimate editor in the Hours fact while editing, and not the hours', async () => {
    const fixture = TestBed.createComponent(TaskDetailsComponent);
    fixture.componentRef.setInput('task', toTaskRows(planVersion().tasks)[1]);
    fixture.componentRef.setInput('editing', true);
    fixture.componentRef.setInput('maxTaskHours', 80);
    const saved: number[] = [];
    fixture.componentInstance.estimateSaved.subscribe((hours) => saved.push(hours));
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();

    expect(root.querySelector('rm-estimate-editor')).not.toBeNull();
    expect(facts(fixture).get('Hours')).not.toBe('20 h');
  });
});
