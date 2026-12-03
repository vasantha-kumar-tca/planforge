import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { Icon } from '../../../../shared/ui/icon/icon';
import { WIDE_PANEL_QUERY, matchesMedia } from '../../../../shared/ui/media-query';
import {
  OverflowMenu,
  type OverflowMenuItem,
} from '../../../../shared/ui/overflow-menu/overflow-menu';
import { SelectField, type SelectOption } from '../../../../shared/ui/select-field/select-field';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import {
  type PlanFilterOptions,
  type PlanFilterQuery,
  type PlanTaskStatus,
} from '../../models/plan.model';

/** How long the search waits after the last key before it asks the API. */
export const SEARCH_DEBOUNCE_MS = 300;

const STATUS_OPTIONS: readonly SelectOption[] = [
  { value: 'unassigned', label: 'Unassigned' },
  { value: 'skillGap', label: 'Skill gap' },
];
const STATUS_BY_VALUE: Readonly<Partial<Record<string, PlanTaskStatus>>> = {
  unassigned: 'Unassigned',
  skillGap: 'SkillGap',
};
const VIEW_ACTIONS: readonly OverflowMenuItem[] = [
  { id: 'expand', label: 'Expand all' },
  { id: 'collapse', label: 'Collapse all' },
];

function statusValueOf(status: PlanTaskStatus | undefined): string {
  return status === undefined
    ? ''
    : (Object.entries(STATUS_BY_VALUE).find(([, candidate]) => candidate === status)?.[0] ?? '');
}

/**
 * The filters of the Plan tab: search, assignee, layer and status, with "Clear filters" and the
 * expand and collapse actions. It holds only what the user is typing and reports the query it
 * wants; the page asks the API. From 1200px the fields sit in a row; below, a "Filters (n)" button
 * opens them in a dialog and the search stays in the bar.
 */
@Component({
  selector: 'rm-plan-filter-bar',
  imports: [Button, Dialog, Icon, NgTemplateOutlet, OverflowMenu, SelectField, TextField],
  templateUrl: './plan-filter-bar.component.html',
  styleUrl: './plan-filter-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanFilterBarComponent {
  readonly options = input.required<PlanFilterOptions | null>();
  /** The filters the plan on screen answers. */
  readonly applied = input.required<PlanFilterQuery>();
  readonly isFiltered = input(false);
  /** Expand all and Collapse all belong to the tree; the Charts view turns them off. */
  readonly offersTreeActions = input(true);
  readonly filtersChanged = output<PlanFilterQuery>();
  readonly cleared = output();
  readonly expandAll = output();
  readonly collapseAll = output();

  protected readonly idPrefix = nextUniqueId('rm-filter');
  protected readonly viewActions = VIEW_ACTIONS;
  protected readonly statusOptions = STATUS_OPTIONS;
  protected readonly isRow = matchesMedia(WIDE_PANEL_QUERY);
  protected readonly dialogOpen = signal(false);

  /**
   * What the fields show: the applied filters, until the user types or picks. The source is the
   * applied object itself, so a new object (even an equal one: a failed or ignored pick) resets them.
   */
  protected readonly search = linkedSignal({
    source: this.applied,
    computation: (applied) => applied.q ?? '',
  });
  protected readonly assignee = linkedSignal({
    source: this.applied,
    computation: (applied) => applied.assignee ?? '',
  });
  protected readonly layer = linkedSignal({
    source: this.applied,
    computation: (applied) => applied.layer ?? '',
  });
  protected readonly status = linkedSignal({
    source: this.applied,
    computation: (applied) => statusValueOf(applied.status),
  });

  protected readonly peopleOptions = computed<readonly SelectOption[]>(() =>
    (this.options()?.people ?? []).map((person) => ({
      value: person.memberId,
      label: person.memberName ?? FORMER_MEMBER_NAME,
    })),
  );
  protected readonly layerOptions = computed<readonly SelectOption[]>(() =>
    (this.options()?.layers ?? []).map((layer) => ({ value: layer, label: layer })),
  );
  /** The filters other than the search, for the "Filters (n)" button. */
  protected readonly dialogFilterCount = computed(
    () =>
      [this.applied().assignee, this.applied().layer, this.applied().status].filter(
        (value) => value !== undefined,
      ).length,
  );
  protected readonly filtersLabel = computed(() => {
    const count = this.dialogFilterCount();
    return count === 0 ? 'Filters' : `Filters (${String(count)})`;
  });

  private readonly searchField = viewChild(TextField);
  private timer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.cancelPendingSearch();
    });
  }

  /** Moves keyboard focus to the search, for "no tasks match". */
  focusSearch(): void {
    this.searchField()?.focus();
  }

  protected typeSearch(value: string): void {
    this.search.set(value);
    this.cancelPendingSearch();
    this.timer = setTimeout(() => {
      this.timer = null;
      this.report();
    }, SEARCH_DEBOUNCE_MS);
  }

  protected pickAssignee(value: string): void {
    this.assignee.set(value);
    this.report();
  }

  protected pickLayer(value: string): void {
    this.layer.set(value);
    this.report();
  }

  protected pickStatus(value: string): void {
    this.status.set(value);
    this.report();
  }

  protected clear(): void {
    this.cancelPendingSearch();
    this.cleared.emit();
  }

  protected pickViewAction(id: string): void {
    if (id === 'expand') {
      this.expandAll.emit();
    } else {
      this.collapseAll.emit();
    }
  }

  protected openDialog(): void {
    this.dialogOpen.set(true);
  }

  protected closeDialog(): void {
    this.dialogOpen.set(false);
  }

  private report(): void {
    const q = this.search().trim();
    const status = STATUS_BY_VALUE[this.status()];
    this.filtersChanged.emit({
      ...(q === '' ? {} : { q }),
      ...(this.assignee() === '' ? {} : { assignee: this.assignee() }),
      ...(this.layer() === '' ? {} : { layer: this.layer() }),
      ...(status === undefined ? {} : { status }),
    });
  }

  private cancelPendingSearch(): void {
    if (this.timer !== null) {
      clearTimeout(this.timer);
      this.timer = null;
    }
  }
}
