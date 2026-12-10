import { TestBed } from '@angular/core/testing';
import { SkillChip } from './skill-chip';

describe('SkillChip', () => {
  async function render(years?: number | null): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SkillChip);
    fixture.componentRef.setInput('name', 'C#');
    fixture.componentRef.setInput('proficiency', 5);
    if (years !== undefined) {
      fixture.componentRef.setInput('years', years);
    }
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

  it('shows no years segment when the years are not recorded', async () => {
    const chip = await render(null);

    expect(chip.querySelector('.years')).toBeNull();
    expect(chip.textContent).toBe('C#, proficiency 5');
  });

  it('shows "· 6 yrs" visibly and reads ", 6 years" to a screen reader', async () => {
    const chip = await render(6);

    expect(chip.querySelector('.years')?.textContent).toBe('· 6 yrs');
    expect(chip.querySelector('.years')?.getAttribute('aria-hidden')).toBe('true');
    expect(chip.querySelectorAll('.visually-hidden')[1].textContent).toBe(', 6 years');
  });

  it('uses the singular for one year', async () => {
    const chip = await render(1);

    expect(chip.querySelector('.years')?.textContent).toBe('· 1 yr');
    expect(chip.querySelectorAll('.visually-hidden')[1].textContent).toBe(', 1 year');
  });

  it('shows zero years as a recorded value', async () => {
    const chip = await render(0);

    expect(chip.querySelector('.years')?.textContent).toBe('· 0 yrs');
  });

  it('is display only: nothing in it can take focus', async () => {
    const chip = await render();

    expect(chip.querySelector('a, button, input, select, [tabindex]')).toBeNull();
  });
});
