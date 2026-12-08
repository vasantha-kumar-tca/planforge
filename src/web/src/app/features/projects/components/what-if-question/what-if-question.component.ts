import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { whatIfQuestionText } from '../../data-access/what-if-messages';
import { optionText } from '../../data-access/what-if-view';
import { type WhatIfQuestion } from '../../models/what-if.model';

/** The chat asking which of several people with the same name the user means. */
@Component({
  selector: 'rm-what-if-question',
  imports: [Button],
  templateUrl: './what-if-question.component.html',
  styleUrl: './what-if-question.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WhatIfQuestionComponent {
  readonly question = input.required<WhatIfQuestion>();
  /** The chat is busy: the options look unavailable. */
  readonly unavailable = input(false);

  readonly personChosen = output<string>();

  protected readonly text = computed(() => whatIfQuestionText(this.question().mentionedName));
  protected readonly options = computed(() =>
    this.question().options.map((option) => ({
      memberId: option.memberId,
      label: optionText(option),
    })),
  );
}
