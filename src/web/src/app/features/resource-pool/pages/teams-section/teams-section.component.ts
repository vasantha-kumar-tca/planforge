import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { type ElementRef } from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/ui/empty-state/empty-state';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { FitPanel } from '../../../../shared/ui/fit-panel/fit-panel';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { TeamListComponent } from '../../components/team-list/team-list.component';
import { TeamMembersDialogComponent } from '../../components/team-members-dialog/team-members-dialog.component';
import { TeamNameDialogComponent } from '../../components/team-name-dialog/team-name-dialog.component';
import { type Team } from '../../data-access/models/team.model';
import { ResourcePoolStore } from '../../data-access/resource-pool.store';
import { TeamStore } from '../../data-access/team.store';

/** The open team name dialog: `teamId` is the team being renamed, null when creating. */
interface NameTarget {
  readonly teamId: string | null;
}

function memberCountSentence(count: number): string {
  if (count === 0) {
    return 'It has no members.';
  }
  const stays = count === 1 ? 'member stays' : 'members stay';
  return `Its ${String(count)} ${stays} in the pool with no team.`;
}

/**
 * The Teams panel of the Resource pool page: the list of teams and the dialogs to create, rename,
 * fill and delete one. It decides which dialog is open and where focus goes when one closes; the
 * team store does the work.
 */
@Component({
  selector: 'rm-teams-section',
  imports: [
    Button,
    ConfirmDialog,
    EmptyState,
    ErrorState,
    FitPanel,
    SkeletonRows,
    TeamListComponent,
    TeamMembersDialogComponent,
    TeamNameDialogComponent,
  ],
  templateUrl: './teams-section.component.html',
  styleUrl: './teams-section.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TeamsSectionComponent {
  protected readonly store = inject(ResourcePoolStore);
  protected readonly teamStore = inject(TeamStore);

  protected readonly nameTarget = signal<NameTarget | null>(null);
  protected readonly membersTargetId = signal<string | null>(null);
  protected readonly deletingTeamId = signal<string | null>(null);

  protected readonly teamsHeading = computed(() =>
    this.teamStore.loadStatus() === 'loaded'
      ? `Teams (${String(this.teamStore.teams().length)})`
      : 'Teams',
  );
  protected readonly hasTeams = computed(() => this.teamStore.teams().length > 0);
  protected readonly nameDialogMode = computed(() =>
    this.nameTarget()?.teamId === null ? 'create' : 'rename',
  );
  protected readonly nameDialogInitial = computed(
    () => this.teamById(this.nameTarget()?.teamId ?? null)?.name ?? '',
  );
  protected readonly membersTeam = computed(() => this.teamById(this.membersTargetId()));
  protected readonly deletingTeam = computed(() => this.teamById(this.deletingTeamId()));
  protected readonly deleteTeamHeading = computed(
    () => `Delete ${this.deletingTeam()?.name ?? ''}?`,
  );
  protected readonly deleteTeamMessage = computed(() => {
    const count = this.deletingTeam()?.memberCount ?? 0;
    return `${memberCountSentence(count)} Plans already made keep this team's name.`;
  });

  private readonly injector = inject(Injector);
  private readonly teamsHeadingElement = viewChild<ElementRef<HTMLElement>>('teamsHeadingElement');
  private readonly teamList = viewChild(TeamListComponent);
  /** What opened the New team dialog, so focus can go back to it. */
  private newTeamOpener: HTMLElement | null = null;

  /** Opens the New team dialog; the clicked button gets focus back when it closes. */
  openNewTeamDialog(event: Event): void {
    const opener = event.currentTarget;
    this.newTeamOpener = opener instanceof HTMLElement ? opener : null;
    this.openNameDialog({ teamId: null });
  }

  protected async retryTeams(): Promise<void> {
    await this.teamStore.loadTeams();
    this.focusAfterRender(() => {
      this.focusTeamsHeading();
    });
  }

  protected openRenameDialog(teamId: string): void {
    this.newTeamOpener = null;
    this.openNameDialog({ teamId });
  }

  protected async saveTeamName(name: string): Promise<void> {
    const target = this.nameTarget();
    if (target === null) {
      return;
    }
    if (target.teamId === null) {
      const created = await this.teamStore.createTeam(name);
      if (created !== null) {
        this.nameTarget.set(null);
        this.focusAfterRender(() => this.teamList()?.focusAction(created.id, 'members'));
      }
      return;
    }
    const teamId = target.teamId;
    if ((await this.teamStore.renameTeam(teamId, name)) === 'saved') {
      this.nameTarget.set(null);
      this.focusAfterRender(() => this.teamList()?.focusAction(teamId, 'menu'));
    }
  }

  /** Cancel, Escape, or Close after "no longer exists": focus goes back to what opened the dialog. */
  protected cancelNameDialog(): void {
    const renamedId = this.nameTarget()?.teamId ?? null;
    const wasGone = this.teamStore.isTeamGone();
    this.nameTarget.set(null);
    this.teamStore.clearSaveErrors();
    this.focusAfterRender(() => {
      if (renamedId === null) {
        this.focusNewTeamOpener();
      } else if (wasGone) {
        this.focusTeamsHeading();
      } else {
        this.teamList()?.focusAction(renamedId, 'menu');
      }
    });
  }

  protected openMembersDialog(teamId: string): void {
    this.store.clearStatusMessage();
    this.teamStore.clearSaveErrors();
    this.membersTargetId.set(teamId);
  }

  protected async saveTeamMembers(memberIds: readonly string[]): Promise<void> {
    const teamId = this.membersTargetId();
    if (teamId === null) {
      return;
    }
    if ((await this.teamStore.setTeamMembers(teamId, memberIds)) === 'saved') {
      this.membersTargetId.set(null);
      this.focusAfterRender(() => this.teamList()?.focusAction(teamId, 'members'));
    }
  }

  protected cancelMembersDialog(): void {
    const teamId = this.membersTargetId();
    const wasGone = this.teamStore.isTeamGone();
    this.membersTargetId.set(null);
    this.teamStore.clearSaveErrors();
    this.focusAfterRender(() => {
      if (wasGone || teamId === null) {
        this.focusTeamsHeading();
      } else {
        this.teamList()?.focusAction(teamId, 'members');
      }
    });
  }

  protected openDeleteTeamDialog(teamId: string): void {
    this.store.clearStatusMessage();
    this.teamStore.clearDeleteError();
    this.deletingTeamId.set(teamId);
  }

  protected async confirmDeleteTeam(): Promise<void> {
    const teamId = this.deletingTeamId();
    if (teamId === null) {
      return;
    }
    const outcome = await this.teamStore.deleteTeam(teamId);
    if (outcome === 'failed') {
      return;
    }
    this.deletingTeamId.set(null);
    this.focusAfterRender(() => {
      this.focusTeamsHeading();
    });
  }

  protected cancelDeleteTeam(): void {
    const teamId = this.deletingTeamId();
    this.deletingTeamId.set(null);
    if (teamId !== null) {
      this.focusAfterRender(() => this.teamList()?.focusAction(teamId, 'menu'));
    }
  }

  protected clearTeamNameErrors(): void {
    this.teamStore.clearNameErrors();
  }

  private teamById(teamId: string | null): Team | undefined {
    return teamId === null ? undefined : this.teamStore.teams().find((team) => team.id === teamId);
  }

  private openNameDialog(target: NameTarget): void {
    this.store.clearStatusMessage();
    this.teamStore.clearSaveErrors();
    this.nameTarget.set(target);
  }

  private focusNewTeamOpener(): void {
    this.newTeamOpener?.focus();
  }

  private focusTeamsHeading(): void {
    this.teamsHeadingElement()?.nativeElement.focus();
  }

  private focusAfterRender(focus: () => void): void {
    afterNextRender(focus, { injector: this.injector });
  }
}
