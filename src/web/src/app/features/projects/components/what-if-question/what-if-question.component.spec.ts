import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { MEMBER_ANNA, MEMBER_BEN } from '../../testing/plan-hierarchy.testing';
import { question } from '../../testing/what-if.testing';
import { WhatIfQuestionComponent } from './what-if-question.component';

describe('WhatIfQuestionComponent', () => {
  let fixture: ComponentFixture<WhatIfQuestionComponent>;

  function buttons(): HTMLButtonElement[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [WhatIfQuestionComponent],
    }).compileComponents();
    fixture = TestBed.createComponent(WhatIfQuestionComponent);
    fixture.componentRef.setInput('question', question());
    await fixture.whenStable();
  });

  it('asks which person is meant and shows one button per option', () => {
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Which Ben do you mean?');
    expect(buttons().map((button) => button.textContent.trim())).toEqual([
      'Ben Ortiz · 40 h a week · Angular, SQL',
      'Ben Carter · 32 h a week · Java · not on this plan',
    ]);
  });

  it('marks the first option as the one focus moves to', () => {
    expect(buttons()[0].hasAttribute('data-what-if-first-option')).toBe(true);
    expect(buttons()[1].hasAttribute('data-what-if-first-option')).toBe(false);
  });

  it('emits the chosen member', () => {
    const chosen: string[] = [];
    fixture.componentInstance.personChosen.subscribe((memberId) => chosen.push(memberId));

    buttons()[0].click();
    buttons()[1].click();

    expect(chosen).toEqual([MEMBER_BEN, MEMBER_ANNA]);
  });

  it('ignores a click while the chat is busy', async () => {
    const chosen: string[] = [];
    fixture.componentInstance.personChosen.subscribe((memberId) => chosen.push(memberId));
    fixture.componentRef.setInput('unavailable', true);
    await fixture.whenStable();

    buttons()[0].click();

    expect(chosen).toEqual([]);
    expect(buttons()[0].getAttribute('aria-disabled')).toBe('true');
  });
});
