import { ChangeDetectionStrategy, Component, input, output, viewChild } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { EXPLANATIONS_FOR_CURRENT_ONLY_MESSAGE } from '../../data-access/plan-version-messages';
import { type TaskCommentaryView } from '../../data-access/commentary-view';
import { type TaskRowView } from '../../data-access/task-row-view';
import { EstimateEditorComponent } from '../estimate-editor/estimate-editor.component';

/**
 * The body of the Plan tab's dialog for one task: layer, skill, hours (and the hours editor), who does it (or
 * why nobody does), the pin and what it depends on. Its story and epic are the breadcrumb. It shows the row it
 * is given and decides nothing.
 */
@Component({
  selector: 'rm-task-details',
  imports: [EstimateEditorComponent, Icon],
  templateUrl: './task-details.component.html',
  styleUrl: './task-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TaskDetailsComponent {
  protected readonly currentOnlyText = EXPLANATIONS_FOR_CURRENT_ONLY_MESSAGE;

  readonly task = input.required<TaskRowView>();
  /** The "Why" of this task, from the commentary; null while the page has none to give. */
  readonly commentary = input<TaskCommentaryView | null>(null);
  /** The hours editor is open in the Hours fact. */
  readonly editing = input(false);
  readonly saving = input(false);
  /** The API's message for the hours field. */
  readonly fieldError = input<string | null>(null);
  /** The largest estimate the API accepts (`policy.maxTaskHours`), shown in the editor's hint. */
  readonly maxTaskHours = input.required<number>();
  readonly estimateSaved = output<number>();
  readonly editCancelled = output();

  private readonly editor = viewChild(EstimateEditorComponent);

  /** Moves keyboard focus to the hours field, where its message is read. */
  focusHoursField(): void {
    this.editor()?.focusField();
  }
}
