import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { MEMBER_ANNA } from '../../testing/plan-hierarchy.testing';
import { leaveChange, preview, previewWithQuestion } from '../../testing/what-if.testing';
import { WhatIfPreviewComponent } from './what-if-preview.component';

describe('WhatIfPreviewComponent', () => {
  let fixture: ComponentFixture<WhatIfPreviewComponent>;

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent;
  }

  function button(label: string): HTMLButtonElement | undefined {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
  }

  async function show(
    value = preview(),
    inputs: Record<string, unknown> = { actionable: true },
  ): Promise<void> {
    fixture.componentRef.setInput('preview', value);
    for (const [name, inputValue] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, inputValue);
    }
    await fixture.whenStable();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [WhatIfPreviewComponent] }).compileComponents();
    fixture = TestBed.createComponent(WhatIfPreviewComponent);
  });

  it('shows a ready leave with its hours and the effect on the person', async () => {
    await show();

    expect(text()).toContain('Ready');
    expect(text()).toContain('Leave: Asha Rao, 80 h');
    expect(text()).toContain('Effect');
    expect(text()).toContain('Asha Rao');
    expect(text()).toContain('288 h → 224 h');
  });

  it('offers Discard and Apply as the next version', async () => {
    await show();
    const applied: string[] = [];
    fixture.componentInstance.applyRequested.subscribe(() => applied.push('apply'));
    fixture.componentInstance.discardRequested.subscribe(() => applied.push('discard'));

    button('Apply as version 4')?.click();
    button('Discard')?.click();

    expect(applied).toEqual(['apply', 'discard']);
  });

  it('hides Apply when the API says the preview cannot be applied', async () => {
    await show(preview({ canApply: false }));

    expect(button('Discard')).toBeDefined();
    expect(button('Apply as version 4')).toBeUndefined();
  });

  it('says why a rejected change was not applied', async () => {
    await show(
      preview({
        canApply: false,
        impact: null,
        changes: [
          leaveChange({
            status: 'rejected',
            rejectionReason: 'NotOnPlan',
            memberName: 'Asha Rao',
          }),
        ],
      }),
    );

    expect(text()).toContain('Not applied');
    expect(text()).toContain('Asha Rao is not on this plan.');
  });

  it('marks a change that needs a choice with a word, not only an icon', async () => {
    await show(previewWithQuestion());

    expect(text()).toContain('Needs a choice');
    expect(text()).toContain('Choose a person below.');
  });

  it('tags a placeholder and lists its skills', async () => {
    await show(
      preview({
        changes: [
          leaveChange({
            kind: 'addPlaceholder',
            memberId: null,
            memberName: null,
            mentionedName: null,
            leaveWeeks: null,
            leaveHours: null,
            placeholderLabel: 'Senior Angular dev',
            placeholderSkills: [{ skillName: 'Angular', proficiency: 4 }],
          }),
        ],
        impact: {
          memberHours: [
            {
              memberId: MEMBER_ANNA,
              memberName: 'Senior Angular dev',
              isPlaceholder: true,
              fromHours: 0,
              toHours: 40,
            },
          ],
          newlyUnassignedTasks: [],
        },
      }),
    );

    expect(text()).toContain('Add placeholder: Senior Angular dev');
    expect(text()).toContain('(Senior Angular)');
    const effectRow = (fixture.nativeElement as HTMLElement).querySelector('.effect-list li');
    expect(effectRow?.textContent.replace(/\s+/g, ' ').trim()).toMatch(
      /^Senior Angular dev: Placeholder \S/,
    );
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.tag').length).toBe(2);
  });

  it('lists tasks that lose their assignee with the reason', async () => {
    await show(
      preview({
        impact: {
          memberHours: [],
          newlyUnassignedTasks: [
            { taskId: 'T14', title: 'Build form', reason: 'No one has Angular.' },
          ],
        },
      }),
    );

    expect(text()).toContain('T14 Build form: No one has Angular.');
  });

  it('notes text that was not a change', async () => {
    await show(preview({ hasUnrecognisedText: true }));

    expect(text()).toContain('Part of your message did not describe a change');
  });

  it('says so when no change was found', async () => {
    await show(preview({ changes: [], canApply: false, impact: null }));

    expect(text()).toContain('That message does not describe a change to this plan');
  });

  it('does not add the "part of your message" note when no change was found', async () => {
    await show(preview({ changes: [], canApply: false, impact: null, hasUnrecognisedText: true }));

    expect(text()).toContain('That message does not describe a change to this plan');
    expect(text()).not.toContain('Part of your message');
  });

  it.each([
    ['discarded', 'Discarded'],
    ['replaced', 'Replaced by a newer preview'],
    ['stale', 'Out of date: the plan changed'],
  ] as const)('shows %s as a line and no buttons', async (state, line) => {
    await show(preview(), { actionable: false, closedState: state });

    expect(text()).toContain(line);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('button').length).toBe(0);
  });

  it('shows which version an applied card made', async () => {
    await show(preview(), { actionable: false, closedState: 'applied', appliedNumber: 4 });

    expect(text()).toContain('Applied as version 4');
  });

  it('has no buttons when it is not the open preview', async () => {
    await show(preview(), { actionable: false });

    expect((fixture.nativeElement as HTMLElement).querySelectorAll('button').length).toBe(0);
  });

  it('shows Apply as busy while saving', async () => {
    await show(preview(), { actionable: true, applying: true });

    expect(button('Saving…')?.getAttribute('aria-disabled')).toBe('true');
  });
});
