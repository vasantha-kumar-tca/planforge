import { ChangeDetectionStrategy, Component, input } from '@angular/core';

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
}
