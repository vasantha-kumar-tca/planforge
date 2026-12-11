import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { TEAM_GONE_MESSAGE } from '../../data-access/resource-pool-messages';

export type TeamNameDialogMode = 'create' | 'rename';

/**
 * The New team and Rename team dialog: one name field. It checks nothing itself; the API's
 * messages (blank, too long, duplicate) come back through `errors` and show under the label,
 * and the dialog stays open. The page creates it when it opens and destroys it when it closes.
 */
@Component({
  selector: 'rm-team-name-dialog',
  imports: [Button, Dialog, TextField],
  templateUrl: './team-name-dialog.component.html',
  styleUrl: './team-name-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamNameDialogComponent {
  readonly mode = input.required<TeamNameDialogMode>();
  /** The name to start from when renaming; empty when creating. */
  readonly initialName = input('');
  /** The API's limit for a team name, shown in the hint. */
  readonly maxLength = input.required<number>();
  readonly saving = input(false);
  /** The API's messages for the name of the last save. */
  readonly errors = input<readonly string[]>([]);
  /** A message for a failed save that is not about the name. */
  readonly formError = input<string | null>(null);
  /** The team was deleted meanwhile: the field is replaced by a message and Close. */
  readonly teamGone = input(false);
  readonly submitted = output<string>();
  readonly cancelled = output();
  /** The user changed the name, so the API's messages are out of date. */
  readonly nameEdited = output();

  protected readonly formId = nextUniqueId('rm-team-name');
  protected readonly fieldId = `${this.formId}-name`;
  protected readonly goneMessage = TEAM_GONE_MESSAGE;
  protected readonly heading = computed(() =>
    this.mode() === 'create' ? 'New team' : 'Rename team',
  );
  protected readonly submitLabel = computed(() =>
    this.mode() === 'create' ? 'Create team' : 'Save name',
  );
  protected readonly hint = computed(() => `Up to ${String(this.maxLength())} characters, unique.`);
  protected readonly name = linkedSignal(() => this.initialName());
  protected readonly allErrors = computed(() => {
    const formError = this.formError();
    return formError === null ? this.errors() : [...this.errors(), formError];
  });

  private readonly injector = inject(Injector);
  private readonly nameField = viewChild(TextField);
  private readonly closeButton = viewChild<string, ElementRef<HTMLButtonElement>>('closeButton', {
    read: ElementRef,
  });

  constructor() {
    afterNextRender(() => this.nameField()?.focus(), { injector: this.injector });
    effect(() => {
      if (this.teamGone()) {
        afterNextRender(() => this.closeButton()?.nativeElement.focus(), {
          injector: this.injector,
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.saving()) {
      this.submitted.emit(this.name());
    }
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }

  protected edit(value: string): void {
    this.name.set(value);
    this.nameEdited.emit();
  }
}
