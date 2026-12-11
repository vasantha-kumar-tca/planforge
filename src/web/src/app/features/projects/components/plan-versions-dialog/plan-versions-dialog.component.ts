import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SelectField, type SelectOption } from '../../../../shared/ui/select-field/select-field';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type PlanVersionSummary } from '../../models/plan-version.model';
import {
  COMPARE_SAME_VERSION_MESSAGE,
  NOT_ENOUGH_VERSIONS_MESSAGE,
  VERSIONS_LOADING_LABEL,
  VERSIONS_LOAD_FAILED_MESSAGE,
  restoreHeading,
  restoreMessage,
} from '../../data-access/plan-version-messages';
import { madeByText, versionLabel } from '../../data-access/plan-version-view';
import { planningScopeLine } from '../../planning-scope-line';

/** The two versions chosen to compare: older first as the user chose them. */
export interface CompareChoice {
  readonly fromId: string;
  readonly toId: string;
}

export type VersionsViewState = 'loading' | 'ready' | 'failed';
export type VersionsRestoreState = 'idle' | 'busy' | 'error';

interface VersionRow {
  readonly summary: PlanVersionSummary;
  readonly label: string;
  readonly madeBy: string;
  /** "Scope: Entire pool" and the like. */
  readonly scopeLine: string;
  readonly viewing: boolean;
  /** The text tag: "Current", "Viewing" or null. */
  readonly tag: string | null;
}

/**
 * The versions of the plan, newest first: a form to compare two of them and a table with View and
 * Restore. Restore asks first, inside the dialog (nothing is deleted, so the question is calm).
 * It owns no data: the page decides what happens with each request.
 */
@Component({
  selector: 'rm-plan-versions-dialog',
  imports: [Button, DatePipe, Dialog, ErrorState, SelectField, SkeletonRows],
  templateUrl: './plan-versions-dialog.component.html',
  styleUrl: './plan-versions-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanVersionsDialogComponent {
  readonly open = input(false);
  /** Newest first. */
  readonly versions = input.required<readonly PlanVersionSummary[]>();
  /** The version the Plan tab shows, marked "Viewing"; null for the current one. */
  readonly viewingVersionId = input<string | null>(null);
  readonly viewState = input<VersionsViewState>('ready');
  readonly restoreState = input<VersionsRestoreState>('idle');
  readonly restoreError = input<string | null>(null);
  /** The restore found the plan had moved on: the message offers Reload. */
  readonly restoreStale = input(false);

  readonly compareRequested = output<CompareChoice>();
  readonly viewRequested = output<string>();
  readonly restoreRequested = output<string>();
  /** Try again after a failed list, or Reload after a stale restore. */
  readonly retryRequested = output();
  readonly closed = output();

  protected readonly introId = nextUniqueId('rm-versions-intro');
  protected readonly noteId = nextUniqueId('rm-versions-note');
  protected readonly selectIds = {
    from: nextUniqueId('rm-versions-from'),
    to: nextUniqueId('rm-versions-to'),
  };
  protected readonly loadingLabel = VERSIONS_LOADING_LABEL;
  protected readonly failedHeading = VERSIONS_LOAD_FAILED_MESSAGE;
  protected readonly failedMessage = 'Check your connection, then try again.';
  protected readonly notEnoughText = NOT_ENOUGH_VERSIONS_MESSAGE;
  protected readonly skeletonRows = 3;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly hasSeveral = computed(() => this.versions().length > 1);
  protected readonly options = computed<SelectOption[]>(() =>
    this.versions().map((version) => ({
      value: version.versionId,
      label: versionLabel(version.number),
    })),
  );
  /** The version before the current one, and the current one. */
  protected readonly fromId = linkedSignal(() => this.versions().at(1)?.versionId ?? '');
  protected readonly toId = linkedSignal(() => this.versions().at(0)?.versionId ?? '');
  protected readonly sameChosen = computed(
    () => this.fromId() !== '' && this.fromId() === this.toId(),
  );
  protected readonly sameErrors = computed(() =>
    this.sameChosen() ? [COMPARE_SAME_VERSION_MESSAGE] : [],
  );
  protected readonly compareUnavailable = computed(
    () => !this.hasSeveral() || this.sameChosen() || this.restoreState() === 'busy',
  );

  /** The version whose restore is being asked about; closed when the dialog or the list changes. */
  protected readonly confirmingId = linkedSignal<
    { readonly open: boolean; readonly versions: readonly PlanVersionSummary[] },
    string | null
  >({
    source: () => ({ open: this.open(), versions: this.versions() }),
    computation: () => null,
  });
  protected readonly confirming = computed(() => {
    const id = this.confirmingId();
    return id === null ? null : (this.versions().find((entry) => entry.versionId === id) ?? null);
  });
  protected readonly confirmHeading = computed(() => {
    const version = this.confirming();
    return version === null ? '' : restoreHeading(version.number);
  });
  protected readonly confirmText = computed(() => {
    const version = this.confirming();
    const current = this.versions().find((entry) => entry.isCurrent);
    return version === null || current === undefined
      ? ''
      : restoreMessage(version.number, current.number + 1, current.number);
  });

  protected readonly rows = computed<VersionRow[]>(() =>
    this.versions().map((summary) => {
      const viewing = summary.versionId === (this.viewingVersionId() ?? this.currentId());
      return {
        summary,
        label: versionLabel(summary.number),
        madeBy: madeByText(summary),
        scopeLine: planningScopeLine(summary.scope),
        viewing,
        tag: summary.isCurrent ? 'Current' : viewing ? 'Viewing' : null,
      };
    }),
  );
  private readonly currentId = computed(
    () => this.versions().find((entry) => entry.isCurrent)?.versionId ?? null,
  );

  protected compare(): void {
    if (!this.compareUnavailable()) {
      this.compareRequested.emit({ fromId: this.fromId(), toId: this.toId() });
    }
  }

  protected askRestore(versionId: string): void {
    this.confirmingId.set(versionId);
    afterNextRender(
      () => {
        this.host.nativeElement.querySelector<HTMLElement>('[data-confirm-cancel]')?.focus();
      },
      { injector: this.injector },
    );
  }

  protected cancelRestore(): void {
    const versionId = this.confirmingId();
    this.confirmingId.set(null);
    afterNextRender(
      () => {
        this.host.nativeElement
          .querySelector<HTMLElement>(`[data-restore="${versionId ?? ''}"]`)
          ?.focus();
      },
      { injector: this.injector },
    );
  }

  protected confirmRestore(): void {
    const versionId = this.confirmingId();
    if (versionId !== null && this.restoreState() !== 'busy') {
      this.restoreRequested.emit(versionId);
    }
  }

  protected escape(): void {
    if (this.confirmingId() !== null) {
      this.cancelRestore();
    } else {
      this.closed.emit();
    }
  }
}
