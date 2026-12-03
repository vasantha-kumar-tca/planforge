import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { MEMBER_ANNA, MEMBER_BEN, memberUtilisation } from '../../testing/planning.testing';
import { PinMemberDialogComponent, type PinnableTask } from './pin-member-dialog.component';

const TASK: PinnableTask = {
  taskId: 'T1',
  title: 'Set up the database',
  skillName: 'SQL',
  minimumProficiency: 3,
  estimatedHours: 16,
  pinnedMemberId: null,
};

describe('PinMemberDialogComponent', () => {
  async function render(
    task: PinnableTask = TASK,
    error: string | null = null,
  ): Promise<ComponentFixture<PinMemberDialogComponent>> {
    const fixture = TestBed.createComponent(PinMemberDialogComponent);
    fixture.componentRef.setInput('task', task);
    fixture.componentRef.setInput('members', [
      memberUtilisation(),
      memberUtilisation({ memberId: MEMBER_BEN, memberName: 'Ben Cole', assignedHours: 8 }),
      memberUtilisation({ memberId: 'gone', memberName: null }),
    ]);
    fixture.componentRef.setInput('error', error);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function radios(fixture: ComponentFixture<unknown>): HTMLInputElement[] {
    return Array.from(root(fixture).querySelectorAll('input[type="radio"]'));
  }

  function pinButton(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === 'Pin',
    );
    if (found === undefined) {
      throw new Error('No Pin button.');
    }
    return found;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('names the task, what it needs and every person with their load', async () => {
    const fixture = await render();

    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Pin T1 Set up the database',
    );
    expect(root(fixture).textContent).toContain('Needs SQL, level 3+ · 16 h');
    expect(radios(fixture)).toHaveLength(3);
    expect(root(fixture).textContent).toContain('Ben Cole');
    expect(root(fixture).textContent).toContain('8 of 72 h assigned');
  });

  it('asks for a person before it pins', async () => {
    const fixture = await render();
    const chosen: string[] = [];
    fixture.componentInstance.pinChosen.subscribe((memberId) => chosen.push(memberId));

    pinButton(fixture).click();
    await fixture.whenStable();

    expect(chosen).toEqual([]);
    expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toBe(
      'Choose a person.',
    );
    expect(document.activeElement).toBe(radios(fixture)[0]);
  });

  it('hands back the chosen person', async () => {
    const fixture = await render();
    const chosen: string[] = [];
    fixture.componentInstance.pinChosen.subscribe((memberId) => chosen.push(memberId));

    radios(fixture)[1]?.click();
    await fixture.whenStable();
    pinButton(fixture).click();

    expect(chosen).toEqual([MEMBER_BEN]);
  });

  it('starts at the current pin when the task is repinned', async () => {
    const fixture = await render({ ...TASK, pinnedMemberId: MEMBER_ANNA });

    expect(requireElement(root(fixture), 'h2', HTMLElement).textContent).toBe(
      'Change pin for T1 Set up the database',
    );
    expect(radios(fixture)[0]?.checked).toBe(true);
  });

  it('shows the API message and puts focus back on the people', async () => {
    const fixture = await render(TASK, 'This person is not in the pool.');

    expect(requireElement(root(fixture), '[role="alert"]', HTMLElement).textContent).toBe(
      'This person is not in the pool.',
    );
    expect(document.activeElement).toBe(radios(fixture)[0]);
  });

  it('closes without a change on Cancel', async () => {
    const fixture = await render();
    let cancelled = 0;
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);

    const cancel = Array.from(root(fixture).querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === 'Cancel',
    );
    cancel?.click();

    expect(cancelled).toBe(1);
  });
});
