import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { IconButton } from '../../../../shared/ui/icon-button/icon-button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { OverflowMenu } from '../../../../shared/ui/overflow-menu/overflow-menu';
import { StatusChip } from '../../../../shared/ui/status-chip/status-chip';
import { type TreeRowView } from '../../data-access/plan-tree-rows';
import { type EstimateChangeRequest } from '../../models/plan.model';
import { EstimateEditorComponent } from './estimate-editor.component';
import { rowAction, type RowAction } from './plan-tree-keys';

function selectorOf(key: string): string {
  return `tr[data-row="${CSS.escape(key)}"]`;
}

function rowElementOf(target: EventTarget | null): HTMLElement | null {
  return target instanceof Element ? target.closest<HTMLElement>('tr[data-row]') : null;
}

/**
 * The plan as a WAI-ARIA tree grid: epics, stories and tasks as rows with their roll-ups, and the
 * estimate editor in a task row. It shows the rows it is given (visible ones, in the API's order)
 * and decides nothing; the page owns the expansion, the selection and the saving.
 *
 * Keyboard: the grid is one tab stop (a roving `tabindex` on the rows). In row mode the arrow keys,
 * Home, End, Enter and F2 act on rows (`plan-tree-keys.ts`); Right on a task, or Ctrl+Right, enters
 * cell mode, where Left and Right move between the row's buttons and Escape returns to the row.
 * Keys typed in the estimate editor or in an open menu are left alone.
 *
 * Below 600px a table cannot reflow, so each row becomes a grid and the cells keep explicit roles.
 */
@Component({
  selector: 'rm-plan-tree',
  imports: [EstimateEditorComponent, Icon, IconButton, OverflowMenu, StatusChip],
  templateUrl: './plan-tree.component.html',
  styleUrl: './plan-tree.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown)': 'onKeydown($event)', '(focusin)': 'onFocusin($event)' },
})
export class PlanTreeComponent {
  readonly rows = input.required<readonly TreeRowView[]>();
  /** The id of the element that describes the grid, the summary line. */
  readonly describedBy = input<string | null>(null);
  /** The largest estimate the API accepts (`policy.maxTaskHours`), shown in the editor's hint. */
  readonly maxTaskHours = input.required<number>();
  readonly editingTaskId = input<string | null>(null);
  /** An estimate is being saved: starting another edit is unavailable until the answer arrives. */
  readonly saving = input(false);
  /** The API's message for the hours field. */
  readonly fieldError = input<string | null>(null);
  /** The row whose details are open: highlighted. */
  readonly selectedKey = input<string | null>(null);
  /** The id of the details panel, named by the open row's button in `aria-controls`. */
  readonly panelId = input<string | null>(null);
  readonly toggled = output<string>();
  readonly detailsRequested = output<string>();
  readonly editStarted = output<string>();
  readonly editCancelled = output();
  readonly estimateSaved = output<EstimateChangeRequest>();
  /** More › Pin to a person… or Change pin…: the task ID. */
  readonly pinRequested = output<string>();
  /** More › Unpin: the task ID. */
  readonly unpinRequested = output<string>();

  /** The row that was last focused; it holds the one tab stop. */
  private readonly activeKey = signal<string | null>(null);
  protected readonly tabStopKey = computed(() => {
    const rows = this.rows();
    const active = this.activeKey();
    return rows.some((row) => row.key === active) ? active : (rows.at(0)?.key ?? null);
  });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly editor = viewChild(EstimateEditorComponent);

  /** Moves keyboard focus to a row (row mode). */
  focusRow(key: string): void {
    this.activeKey.set(key);
    this.afterRender(() => {
      this.host.nativeElement.querySelector<HTMLElement>(selectorOf(key))?.focus();
    });
  }

  /**
   * Moves keyboard focus to the Edit button of a task. Below 600px the actions are not shown, so
   * focus goes to the task's row instead of falling to the page (WCAG 2.4.3).
   */
  focusEditButton(taskId: string): void {
    this.afterRender(() => {
      const button = this.host.nativeElement.querySelector<HTMLElement>(
        `[data-edit="${CSS.escape(taskId)}"]`,
      );
      if (button?.checkVisibility() === true) {
        button.focus();
      } else {
        this.host.nativeElement.querySelector<HTMLElement>(selectorOf(taskId))?.focus();
      }
    });
  }

  /** Moves keyboard focus to the More button of a task, or to its row when the actions are not shown. */
  focusMoreButton(taskId: string): void {
    this.afterRender(() => {
      const row = this.host.nativeElement.querySelector<HTMLElement>(selectorOf(taskId));
      const button = row?.querySelector<HTMLElement>('rm-overflow-menu button');
      if (button?.checkVisibility() === true) {
        button.focus();
      } else {
        row?.focus();
      }
    });
  }

  /** Moves keyboard focus back to the hours field, where its message is read. */
  focusHoursField(): void {
    this.afterRender(() => {
      this.editor()?.focusField();
    });
  }

  protected onMenu(key: string, id: string): void {
    if (id === 'open') {
      this.detailsRequested.emit(key);
    } else if (id === 'edit') {
      this.editStarted.emit(key);
    } else if (id === 'pin') {
      this.pinRequested.emit(key);
    } else if (id === 'unpin') {
      this.unpinRequested.emit(key);
    }
  }

  protected saveEstimate(taskId: string, estimatedHours: number): void {
    this.estimateSaved.emit({ taskId, estimatedHours });
  }

  protected cancelEdit(taskId: string): void {
    this.editCancelled.emit();
    this.focusEditButton(taskId);
  }

  protected onFocusin(event: FocusEvent): void {
    const key = rowElementOf(event.target)?.dataset['row'];
    if (key !== undefined) {
      this.activeKey.set(key);
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    const target = event.target;
    if (
      !(target instanceof HTMLElement) ||
      event.altKey ||
      event.metaKey ||
      target.closest('rm-estimate-editor, [role="menu"]') !== null
    ) {
      return;
    }
    const rowElement = rowElementOf(target);
    if (rowElement === null) {
      return;
    }
    const handled =
      target === rowElement
        ? this.onRowKey(event, rowElement)
        : this.onCellKey(event, target, rowElement);
    if (handled) {
      event.preventDefault();
    }
  }

  private onRowKey(event: KeyboardEvent, rowElement: HTMLElement): boolean {
    const rows = this.rows();
    const index = rows.findIndex((row) => row.key === rowElement.dataset['row']);
    const action = rowAction(rows, index, event.key, event.ctrlKey);
    if (action === null) {
      return false;
    }
    this.run(action, rowElement);
    return true;
  }

  private run(action: RowAction, rowElement: HTMLElement): void {
    switch (action.type) {
      case 'focusRow':
        this.focusRow(action.key);
        break;
      case 'toggle':
        this.toggled.emit(action.key);
        break;
      case 'open':
        this.detailsRequested.emit(action.key);
        break;
      case 'edit':
        if (!this.saving()) {
          this.editStarted.emit(action.key);
        }
        break;
      case 'enterCells':
        this.controlsOf(rowElement).at(0)?.focus();
        break;
    }
  }

  private onCellKey(event: KeyboardEvent, target: HTMLElement, rowElement: HTMLElement): boolean {
    const controls = this.controlsOf(rowElement);
    const index = controls.indexOf(target);
    if (index < 0) {
      return false;
    }
    if (event.key === 'ArrowRight') {
      controls.at(index + 1)?.focus();
    } else if (event.key === 'ArrowLeft' && index > 0) {
      controls.at(index - 1)?.focus();
    } else if (event.key === 'ArrowLeft' || event.key === 'Escape') {
      rowElement.focus();
    } else {
      return false;
    }
    return true;
  }

  /** The buttons of a row that can take focus, left to right (cell mode). */
  private controlsOf(rowElement: HTMLElement): HTMLElement[] {
    return Array.from(rowElement.querySelectorAll<HTMLElement>('button')).filter(
      (button) =>
        !button.hasAttribute('disabled') &&
        button.closest('rm-estimate-editor') === null &&
        button.checkVisibility(),
    );
  }

  private afterRender(callback: () => void): void {
    afterNextRender(callback, { injector: this.injector });
  }
}
