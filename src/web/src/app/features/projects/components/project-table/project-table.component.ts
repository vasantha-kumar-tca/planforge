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
import { formatCount } from '../../../../shared/format/format-count';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type ProjectSummary } from '../../models/project.model';

export type ProjectRowAction = 'open' | 'edit' | 'delete';

interface ProjectRow {
  readonly id: string;
  readonly name: string;
  readonly weeks: number;
  readonly documents: number;
  /** "12 weeks · 2 documents": the narrow layout's second line, where the columns are hidden. */
  readonly facts: string;
  readonly updatedAt: string;
  readonly editLabel: string;
  readonly deleteLabel: string;
}

function toRow(project: ProjectSummary): ProjectRow {
  return {
    id: project.id,
    name: project.name,
    weeks: project.durationWeeks,
    documents: project.documentCount,
    facts: `${formatCount(project.durationWeeks, 'week', 'weeks')} · ${
      project.documentCount === 0
        ? 'No documents'
        : formatCount(project.documentCount, 'document', 'documents')
    }`,
    updatedAt: project.updatedAt,
    editLabel: `Edit project ${project.name}`,
    deleteLabel: `Delete project ${project.name}`,
  };
}

/**
 * The projects as a table: name (the row's one link), weeks, documents, updated and the Edit and
 * Delete icon buttons. It shows what the API sent and asks for Edit or Delete by project `id`; it
 * decides nothing. The page can return focus to a row control with `focusAction`.
 *
 * Below 600px a table cannot reflow, so each row becomes a grid and the cells carry explicit
 * table roles to keep the semantics.
 */
@Component({
  selector: 'rm-project-table',
  imports: [DatePipe, Icon, IconButton, RouterLink],
  templateUrl: './project-table.component.html',
  styleUrl: './project-table.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectTableComponent {
  readonly projects = input.required<readonly ProjectSummary[]>();
  /** The project whose form is open: its row is highlighted and shows its actions. */
  readonly selectedId = input<string | null>(null);
  readonly edit = output<string>();
  readonly delete = output<string>();

  protected readonly rows = computed(() => this.projects().map(toRow));

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Moves focus to a row's name link (`open`), Edit or Delete button, found by project `id` so a rename cannot lose it. */
  focusAction(projectId: string, action: ProjectRowAction): void {
    const controls = this.host.nativeElement.querySelectorAll<HTMLElement>('[data-action]');
    Array.from(controls)
      .find(
        (control) =>
          control.dataset['projectId'] === projectId && control.dataset['action'] === action,
      )
      ?.focus();
  }
}
