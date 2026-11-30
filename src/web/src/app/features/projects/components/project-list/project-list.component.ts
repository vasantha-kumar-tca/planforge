import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Button } from '../../../../shared/ui/button/button';
import { type ProjectSummary } from '../../models/project.model';

export type ProjectRowAction = 'open' | 'edit' | 'delete';

interface ProjectRow {
  readonly id: string;
  readonly name: string;
  readonly weeksLabel: string;
  readonly documentsLabel: string;
  readonly updatedAt: string;
  readonly editLabel: string;
  readonly deleteLabel: string;
}

function plural(count: number, singular: string, many: string): string {
  return `${String(count)} ${count === 1 ? singular : many}`;
}

function toRow(project: ProjectSummary): ProjectRow {
  return {
    id: project.id,
    name: project.name,
    weeksLabel: plural(project.durationWeeks, 'week', 'weeks'),
    documentsLabel:
      project.documentCount === 0
        ? 'No documents'
        : plural(project.documentCount, 'document', 'documents'),
    updatedAt: project.updatedAt,
    editLabel: `Edit ${project.name}`,
    deleteLabel: `Delete ${project.name}`,
  };
}

/**
 * The projects, one row each, in the order given. It shows what the API sent and asks for Edit or
 * Delete by project `id`; it decides nothing. The page can return focus to a row button with
 * `focusAction`.
 */
@Component({
  selector: 'rm-project-list',
  imports: [Button, DatePipe, RouterLink],
  templateUrl: './project-list.component.html',
  styleUrl: './project-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectListComponent {
  readonly projects = input.required<readonly ProjectSummary[]>();
  readonly editRequested = output<string>();
  readonly deleteRequested = output<string>();

  protected readonly rows = computed(() => this.projects().map(toRow));

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Moves focus to a row's name link (`open`), Edit or Delete button, found by project `id` so a rename cannot lose it. */
  focusAction(projectId: string, action: ProjectRowAction): void {
    const buttons = this.host.nativeElement.querySelectorAll<HTMLElement>('[data-action]');
    Array.from(buttons)
      .find(
        (button) =>
          button.dataset['projectId'] === projectId && button.dataset['action'] === action,
      )
      ?.focus();
  }
}
