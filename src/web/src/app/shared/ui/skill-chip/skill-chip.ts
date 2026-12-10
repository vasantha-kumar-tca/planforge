import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * One skill and its proficiency. Sighted users see "C#  5"; screen readers read
 * "C#, proficiency 5". Display only: not focusable. Put chips in a `<ul role="list">`.
 */
@Component({
  selector: 'rm-skill-chip',
  templateUrl: './skill-chip.html',
  styleUrl: './skill-chip.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkillChip {
  readonly name = input.required<string>();
  readonly proficiency = input.required<number>();
  /** Years of experience in this skill; `null` (the default) shows no years segment. */
  readonly years = input<number | null>(null);

  protected readonly shortYears = computed(() => this.yearsText('yr', 'yrs'));
  protected readonly longYears = computed(() => this.yearsText('year', 'years'));

  private yearsText(singular: string, plural: string): string | null {
    const years = this.years();
    return years === null ? null : `${String(years)} ${years === 1 ? singular : plural}`;
  }
}
