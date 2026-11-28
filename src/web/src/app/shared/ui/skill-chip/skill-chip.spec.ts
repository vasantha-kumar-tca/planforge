import { TestBed } from '@angular/core/testing';
import { SkillChip } from './skill-chip';

describe('SkillChip', () => {
  async function render(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SkillChip);
    fixture.componentRef.setInput('name', 'C#');
    fixture.componentRef.setInput('proficiency', 5);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('reads as "C#, proficiency 5" to a screen reader', async () => {
    const chip = await render();

    expect(chip.textContent).toBe('C#, proficiency 5');
  });

  it('shows the skill name and the proficiency number visibly', async () => {
    const chip = await render();

    expect(chip.querySelector('.name')?.textContent).toBe('C#');
    expect(chip.querySelector('.level')?.textContent).toBe('5');
  });

  it('hides the word "proficiency" from sighted users only', async () => {
    const chip = await render();

    expect(chip.querySelector('.visually-hidden')?.textContent).toBe(', proficiency ');
  });

  it('is display only: nothing in it can take focus', async () => {
    const chip = await render();

    expect(chip.querySelector('a, button, input, select, [tabindex]')).toBeNull();
  });
});
