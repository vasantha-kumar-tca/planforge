import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { originText } from '../../../../shared/ui/origin-tag/origin-tag';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type SwapChatView } from '../../data-access/swap-suggestions.store';
import { type ChoiceSwap, type SwapSuggestion, type TechChoice } from '../../models/planning.model';
import { SwapSuggestionChatComponent } from '../swap-suggestion-chat/swap-suggestion-chat.component';

/** What the dialog hands back; whether a Mandated swap was confirmed is decided afterwards. */
export type SwapDraft = Pick<ChoiceSwap, 'layer' | 'technology' | 'skillName'>;

const TECHNOLOGY_REQUIRED = 'Enter a technology.';
const SKILL_REQUIRED = 'Enter a skill name.';

/**
 * Asks for the technology and skill that replace one choice. Rendered only while open; the
 * page's review decides what happens next. Below the fields, the suggestion chat can fill both in;
 * nothing is saved until Save swap. It checks only that both fields are filled in: the
 * length limits belong to the API.
 */
@Component({
  selector: 'rm-swap-choice-dialog',
  imports: [Button, Dialog, SwapSuggestionChatComponent, TextField],
  templateUrl: './swap-choice-dialog.component.html',
  styleUrl: './swap-choice-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SwapChoiceDialogComponent {
  /** The proposed choice that is being replaced. */
  readonly choice = input.required<TechChoice>();
  /** The pending swap of this layer when the user edits it; null for a first swap. */
  readonly pending = input<ChoiceSwap | null>(null);
  /** The suggestion conversation; the page's store owns it. */
  readonly chat = input.required<SwapChatView>();
  readonly saved = output<SwapDraft>();
  readonly suggestionsAsked = output<string>();
  readonly suggestionsRetried = output();
  readonly cancelled = output();

  protected readonly introId = nextUniqueId('rm-swap-intro');
  protected readonly technologyFieldId = nextUniqueId('rm-swap-technology');
  protected readonly skillFieldId = nextUniqueId('rm-swap-skill');
  protected readonly technology = linkedSignal(() => this.pending()?.technology ?? '');
  protected readonly skillName = linkedSignal(() => this.pending()?.skillName ?? '');
  protected readonly submitted = signal(false);
  private readonly pickedSuggestion = signal<SwapSuggestion | null>(null);

  protected readonly heading = computed(() => `Swap ${this.choice().layer} technology`);
  protected readonly intro = computed(() => {
    const { technology, origin } = this.choice();
    return `Current choice: ${technology} (${originText(origin)}).`;
  });
  protected readonly technologyErrors = computed(() =>
    this.submitted() && this.technology().trim() === '' ? [TECHNOLOGY_REQUIRED] : [],
  );
  protected readonly skillErrors = computed(() =>
    this.submitted() && this.skillName().trim() === '' ? [SKILL_REQUIRED] : [],
  );

  /** The picked suggestion while the fields still hold its values, else null. */
  protected readonly inUseSuggestion = computed(() => {
    const picked = this.pickedSuggestion();
    const inUse =
      picked !== null &&
      picked.technology === this.technology() &&
      picked.skillName === this.skillName();
    return inUse ? picked : null;
  });

  private readonly injector = inject(Injector);
  private readonly technologyField = viewChild(TextField);

  constructor() {
    afterNextRender(() => this.technologyField()?.focus(), { injector: this.injector });
  }

  protected pick(suggestion: SwapSuggestion): void {
    this.technology.set(suggestion.technology);
    this.skillName.set(suggestion.skillName);
    this.pickedSuggestion.set(suggestion);
  }

  protected save(event: Event): void {
    event.preventDefault();
    this.submitted.set(true);
    const technology = this.technology().trim();
    const skillName = this.skillName().trim();
    if (technology === '' || skillName === '') {
      return;
    }
    this.saved.emit({ layer: this.choice().layer, technology, skillName });
  }
}
