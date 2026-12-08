import { TestBed } from '@angular/core/testing';
import { type MemberUtilisation } from '../../models/plan.model';
import { memberUtilisation } from '../../testing/planning.testing';
import { PeopleTableComponent } from './people-table.component';

describe('PeopleTableComponent', () => {
  async function render(members: MemberUtilisation[]): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(PeopleTableComponent);
    fixture.componentRef.setInput('members', members);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function cells(root: HTMLElement, row: number): string[] {
    return Array.from(root.querySelectorAll('tbody tr')[row].children).map((cell) =>
      cell.textContent.trim(),
    );
  }

  it('tags a person a Rebalance change added with the word Placeholder', async () => {
    const member = memberUtilisation();
    const fixture = TestBed.createComponent(PeopleTableComponent);
    fixture.componentRef.setInput('members', [member]);
    fixture.componentRef.setInput('placeholders', [
      {
        memberId: member.memberId,
        label: 'Senior Angular dev',
        weeklyCapacity: 40,
        skills: ['Angular'],
      },
    ]);
    await fixture.whenStable();

    const header = (fixture.nativeElement as HTMLElement).querySelector('tbody th');

    expect(header?.textContent).toContain('Senior Angular dev');
    expect(header?.querySelector('.tag')?.textContent).toBe('Placeholder');
  });

  it('gives each person row a focusable id so a finding can take the user there', async () => {
    const member = memberUtilisation();
    const root = await render([member]);

    const header = root.querySelector('tbody th');

    expect(header?.id).toBe(`member-${member.memberId}`);
    expect(header?.getAttribute('tabindex')).toBe('-1');
  });

  it('lists each person with assigned of available hours and the API percentage', async () => {
    const root = await render([memberUtilisation()]);

    expect(root.querySelector('h3')?.textContent).toBe('People');
    expect(
      Array.from(root.querySelectorAll('thead th')).map((th) => th.textContent.trim()),
    ).toEqual(['Person', 'Hours', 'Utilisation']);
    expect(cells(root, 0)).toEqual(['Anna Berg', '36 of 72 h', '50%']);
    expect(root.querySelector('tbody th')?.getAttribute('scope')).toBe('row');
  });

  it('says No available hours when the person has none', async () => {
    const root = await render([
      memberUtilisation({ availableHours: 0, assignedHours: 0, utilisationPercent: null }),
    ]);

    expect(cells(root, 0)[2]).toBe('No available hours');
  });

  it('calls a deleted person a former member', async () => {
    const root = await render([memberUtilisation({ memberName: null })]);

    expect(cells(root, 0)[0]).toBe('Former member');
  });

  it('says so when the pool is empty', async () => {
    const root = await render([]);

    expect(root.textContent).toContain('No people in the resource pool.');
    expect(root.querySelector('table')).toBeNull();
  });
});
