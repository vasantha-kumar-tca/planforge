import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  ElementRef,
  type OnInit,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { SummaryLine } from '../../../../shared/ui/summary-line/summary-line';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { TeamMemberFormComponent } from '../../components/team-member-form/team-member-form.component';
import { TeamMemberListComponent } from '../../components/team-member-list/team-member-list.component';
import {
  type TeamMember,
  type UpdateTeamMemberRequest,
} from '../../data-access/models/team-member.model';
import { ResourcePoolStore } from '../../data-access/resource-pool.store';

/** The open add or edit dialog: `member` is the member being edited, null when adding. */
interface FormTarget {
  readonly member: TeamMember | null;
}

/**
 * The Resource Pool screen. It decides what is shown (loading, error, empty, list), which dialog
 * is open and where focus goes when a dialog closes; the store does the work and the components
 * only show things and report what the user asked for.
 */
@Component({
  selector: 'rm-resource-pool-page',
  imports: [
    Button,
    ConfirmDialog,
    EmptyState,
    ErrorState,
    FitPanel,
    LoadingState,
    SummaryLine,
    TeamMemberFormComponent,
    TeamMemberListComponent,
    ViewLayout,
  ],
  templateUrl: './resource-pool-page.component.html',
  styleUrl: './resource-pool-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResourcePoolPageComponent implements OnInit {
  protected readonly store = inject(ResourcePoolStore);

  protected readonly formTarget = signal<FormTarget | null>(null);
  protected readonly deleting = signal<TeamMember | null>(null);

  protected readonly isLoading = computed(
    () => this.store.loadStatus() === 'idle' || this.store.loadStatus() === 'loading',
  );
  protected readonly loadingLabel = 'Loading the resource pool…';
  /** What the live region says: the loading label, then the outcome of the last action. */
  protected readonly announcement = computed(() =>
    this.isLoading() ? this.loadingLabel : (this.store.statusMessage() ?? ''),
  );
  protected readonly isPopulated = computed(
    () => this.store.loadStatus() === 'loaded' && this.store.memberCount() > 0,
  );
  protected readonly countLabel = computed(() => {
    const count = this.store.memberCount();
    return `${String(count)} team ${count === 1 ? 'member' : 'members'}`;
  });
  protected readonly isDeleteOpen = computed(() => this.deleting() !== null);
  protected readonly deleteHeading = computed(() => `Delete ${this.deleting()?.name ?? ''}?`);
  protected readonly deleteMessage = computed(
    () =>
      `${this.deleting()?.name ?? ''} will be removed from the resource pool. This cannot be undone.`,
  );

  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly headerAddButton = viewChild<string, ElementRef<HTMLElement>>('headerAdd', {
    read: ElementRef,
  });
  private readonly emptyAddButton = viewChild<string, ElementRef<HTMLElement>>('emptyAdd', {
    read: ElementRef,
  });
  private readonly list = viewChild(TeamMemberListComponent);

  ngOnInit(): void {
    void this.store.loadPool();
  }

  protected async retryLoad(): Promise<void> {
    await this.store.loadPool();
    this.focusAfterRender(() => {
      this.focusHeading();
    });
  }

  protected openAddForm(): void {
    this.openForm({ member: null });
  }

  protected openEditForm(memberId: string): void {
    const member = this.store.members().find((candidate) => candidate.id === memberId);
    if (member !== undefined) {
      this.openForm({ member });
    }
  }

  protected async saveMember(request: UpdateTeamMemberRequest): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    const outcome =
      target.member === null
        ? await this.store.addMember(request)
        : await this.store.updateMember(target.member.id, request);
    if (outcome === 'saved') {
      this.closeForm(target);
      if (target.member === null) {
        this.revealNewestMember();
      }
    }
  }

  /** Cancel, Escape, or Close after "no longer exists" (which also reloads the pool). */
  protected async cancelForm(): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    if (this.store.isMemberGone()) {
      this.closeForm(null);
      await this.store.loadPool();
      this.focusAfterRender(() => {
        this.focusHeading();
      });
      return;
    }
    this.closeForm(target);
  }

  protected clearFieldError(key: string): void {
    this.store.clearFieldError(key);
  }

  protected openDeleteDialog(memberId: string): void {
    const member = this.store.members().find((candidate) => candidate.id === memberId);
    if (member === undefined) {
      return;
    }
    this.store.clearStatusMessage();
    this.store.clearDeleteError();
    this.deleting.set(member);
  }

  protected async confirmDelete(): Promise<void> {
    const member = this.deleting();
    if (member === null) {
      return;
    }
    const position = this.store.members().findIndex((candidate) => candidate.id === member.id);
    const outcome = await this.store.deleteMember(member.id);
    if (outcome === 'failed') {
      return;
    }
    this.deleting.set(null);
    this.focusAfterRender(() => {
      if (outcome === 'deleted') {
        this.focusAfterDelete(position);
      } else {
        this.focusHeading();
      }
    });
  }

  protected cancelDelete(): void {
    const member = this.deleting();
    this.deleting.set(null);
    if (member !== null) {
      this.focusAfterRender(() => {
        this.list()?.focusAction(member.id, 'delete');
      });
    }
  }

  private openForm(target: FormTarget): void {
    this.store.clearStatusMessage();
    this.store.clearSaveErrors();
    this.formTarget.set(target);
  }

  /** Closes the form and returns focus to what opened it; `null` skips the focus (the pool reloads). */
  private closeForm(target: FormTarget | null): void {
    this.formTarget.set(null);
    this.store.clearSaveErrors();
    if (target === null) {
      return;
    }
    const memberId = target.member?.id;
    this.focusAfterRender(() => {
      if (memberId === undefined) {
        this.focusAddButton();
      } else {
        this.list()?.focusAction(memberId, 'edit');
      }
    });
  }

  /** A new member is appended last: scroll it into view while focus stays on Add. */
  private revealNewestMember(): void {
    this.focusAfterRender(() => {
      const newest = this.store.members().at(-1);
      const row = newest === undefined ? undefined : this.list()?.rowElement(newest.id);
      if (row !== undefined) {
        row.scrollIntoView({ block: 'nearest' });
      }
    });
  }

  /** After a delete, focus goes to the Edit button of the row now in that position, else the one before. */
  private focusAfterDelete(position: number): void {
    const remaining = this.store.members();
    const next = remaining.at(position) ?? remaining.at(position - 1);
    if (next === undefined) {
      this.focusAddButton();
    } else {
      this.list()?.focusAction(next.id, 'edit');
    }
  }

  private focusAddButton(): void {
    (this.headerAddButton() ?? this.emptyAddButton())?.nativeElement.focus();
  }

  private focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }

  private focusAfterRender(focus: () => void): void {
    afterNextRender(focus, { injector: this.injector });
  }
}
