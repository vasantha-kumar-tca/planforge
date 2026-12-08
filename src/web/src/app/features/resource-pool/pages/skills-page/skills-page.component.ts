import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  type OnInit,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { ConfirmDialog } from '../../../../shared/ui/confirm-dialog/confirm-dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { LoadingState } from '../../../../shared/ui/loading-state/loading-state';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';
import { AliasGroupFormComponent } from '../../components/alias-group-form/alias-group-form.component';
import { AliasSuggestionsComponent } from '../../components/alias-suggestions/alias-suggestions.component';
import { SkillsPanelComponent } from '../../components/skills-panel/skills-panel.component';
import { ResourcePoolStatusStore } from '../../data-access/resource-pool-status.store';
import {
  SUGGEST_ALERTS,
  type SuggestAlertCopy,
  joinWithAnd,
} from '../../data-access/skill-alias-messages';
import { SkillAliasStore, type SuggestionActionOutcome } from '../../data-access/skill-alias.store';
import { type SkillAliasGroup, type SkillAliasGroupRequest } from '../../models/skill-alias.model';

const LOADING_LABEL = 'Loading skills and aliases…';
const SUGGESTING_LABEL = 'Asking the AI model for alias suggestions… This can take a few seconds.';

/** The open alias group dialog: `group` is the group being edited, null when creating. */
interface AliasFormTarget {
  readonly group: SkillAliasGroup | null;
}

/**
 * The Skills screen: alias suggestions to review, the skills in the pool with their holder counts,
 * and the alias group dialogs. It decides what is shown, which dialog is open and where focus goes;
 * the store does the work and the components only show things and report what the user asked for.
 * Outcomes are announced through the status line (the shared `ResourcePoolStatusStore`).
 */
@Component({
  selector: 'rm-skills-page',
  imports: [
    AliasGroupFormComponent,
    AliasSuggestionsComponent,
    Button,
    ConfirmDialog,
    ErrorState,
    LoadingState,
    SkillsPanelComponent,
    ViewLayout,
  ],
  templateUrl: './skills-page.component.html',
  styleUrl: './skills-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkillsPageComponent implements OnInit {
  protected readonly store = inject(SkillAliasStore);
  protected readonly loadingLabel = LOADING_LABEL;
  protected readonly suggestingLabel = SUGGESTING_LABEL;

  protected readonly formTarget = signal<AliasFormTarget | null>(null);
  protected readonly deleting = signal<SkillAliasGroup | null>(null);

  protected readonly isLoading = computed(
    () => this.store.loadStatus() === 'idle' || this.store.loadStatus() === 'loading',
  );
  /** What the live region announces: progress while in flight, then the outcome of the last action. */
  protected readonly announcement = computed(() => {
    if (this.isLoading()) {
      return LOADING_LABEL;
    }
    return this.store.isSuggesting() ? SUGGESTING_LABEL : (this.status.message() ?? '');
  });
  protected readonly suggestAlert = computed<SuggestAlertCopy | null>(() => {
    const failure = this.store.suggestFailure();
    return failure === null ? null : SUGGEST_ALERTS[failure];
  });
  protected readonly poolSkillNames = computed(() => [
    ...new Set(this.store.skills().flatMap((skill) => [skill.name, ...skill.aliases])),
  ]);
  protected readonly isDeleteOpen = computed(() => this.deleting() !== null);
  protected readonly deleteHeading = computed(
    () => `Delete the alias group ${this.deleting()?.canonicalName ?? ''}?`,
  );
  protected readonly deleteMessage = computed(
    () =>
      `${joinWithAnd(this.deleting()?.aliases ?? [])} will be counted as separate skills again. Team members keep their skills.`,
  );

  protected readonly status = inject(ResourcePoolStatusStore);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly suggestButton = viewChild<string, ElementRef<HTMLElement>>('suggestButton', {
    read: ElementRef,
  });
  private readonly createButton = viewChild<string, ElementRef<HTMLElement>>('createButton', {
    read: ElementRef,
  });
  private readonly suggestions = viewChild(AliasSuggestionsComponent);
  private readonly skillsPanel = viewChild(SkillsPanelComponent);

  ngOnInit(): void {
    void this.store.loadSkillsAndGroups();
  }

  protected async retryLoad(): Promise<void> {
    await this.store.loadSkillsAndGroups();
    this.focusAfterRender(() => {
      this.heading()?.nativeElement.focus();
    });
  }

  protected async suggestAliases(): Promise<void> {
    await this.store.suggestAliases();
  }

  /** The alert's "Try again" disappears as it is pressed, so focus moves to Suggest aliases. */
  protected async retrySuggest(): Promise<void> {
    this.focusAfterRender(() => {
      this.suggestButton()?.nativeElement.focus();
    });
    await this.suggestAliases();
  }

  protected async confirmSuggestion(groupId: string): Promise<void> {
    await this.actOnSuggestion(groupId, () => this.store.confirmGroup(groupId));
  }

  protected async rejectSuggestion(groupId: string): Promise<void> {
    await this.actOnSuggestion(groupId, () => this.store.rejectGroup(groupId));
  }

  protected openCreateForm(): void {
    this.store.clearSuggestFailure();
    this.openForm(null);
  }

  protected editSuggestion(groupId: string): void {
    this.openForm(this.store.suggestedGroups().find((group) => group.id === groupId) ?? null);
  }

  protected editGroup(groupId: string): void {
    this.openForm(this.store.groups().find((group) => group.id === groupId) ?? null);
  }

  protected async saveGroup(request: SkillAliasGroupRequest): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    const outcome =
      target.group === null
        ? await this.store.createGroup(request)
        : await this.store.updateGroup(target.group.id, request);
    if (outcome === 'saved') {
      this.closeForm(target);
      this.revealChangedRow();
    }
  }

  /** Cancel, Escape, or Close after "no longer exists" (which also reloads the page). */
  protected async cancelForm(): Promise<void> {
    const target = this.formTarget();
    if (target === null) {
      return;
    }
    if (this.store.isGroupGone()) {
      this.closeForm(null);
      await this.store.reloadSkillsAndGroups();
      this.focusAfterRender(() => {
        this.skillsPanel()?.focusHeading();
      });
      return;
    }
    this.closeForm(target);
  }

  protected clearFieldError(key: string): void {
    this.store.clearFieldError(key);
  }

  protected openDeleteDialog(groupId: string): void {
    const group = this.store.groups().find((candidate) => candidate.id === groupId);
    if (group === undefined) {
      return;
    }
    this.status.clear();
    this.store.clearDeleteError();
    this.deleting.set(group);
  }

  protected async confirmDelete(): Promise<void> {
    const group = this.deleting();
    if (group === null) {
      return;
    }
    const outcome = await this.store.deleteGroup(group.id);
    if (outcome === 'failed') {
      return;
    }
    this.deleting.set(null);
    this.focusAfterRender(() => {
      this.skillsPanel()?.focusHeading();
    });
  }

  protected cancelDelete(): void {
    const group = this.deleting();
    this.deleting.set(null);
    if (group !== null) {
      this.focusAfterRender(() => {
        this.skillsPanel()?.focusRowAction(group.id, 'delete');
      });
    }
  }

  /** Confirm or Reject: unless it failed, focus goes to the card now in that position. */
  private async actOnSuggestion(
    groupId: string,
    run: () => Promise<SuggestionActionOutcome>,
  ): Promise<void> {
    const position = this.store.suggestedGroups().findIndex((group) => group.id === groupId);
    const outcome = await run();
    if (outcome === 'failed') {
      return;
    }
    this.focusAfterRender(() => {
      this.focusAfterSuggestionHandled(position);
    });
    if (outcome === 'done') {
      this.revealChangedRow();
    }
  }

  /** After a confirm or a save, shows the changed group's row in the skills panel; focus stays put. */
  private revealChangedRow(): void {
    afterNextRender(
      () => {
        const groupId = this.store.lastChangedGroupId();
        if (groupId !== null) {
          this.skillsPanel()?.revealRow(groupId);
        }
      },
      { injector: this.injector },
    );
  }

  /** The Confirm of the card now in that position, else the previous card's, else the heading. */
  private focusAfterSuggestionHandled(position: number): void {
    const remaining = this.store.suggestedGroups();
    const next = remaining.at(position) ?? remaining.at(position - 1);
    if (next === undefined) {
      this.suggestions()?.focusHeading();
    } else {
      this.suggestions()?.focusCardAction(next.id, 'confirm');
    }
  }

  private openForm(group: SkillAliasGroup | null): void {
    this.status.clear();
    this.store.clearFormErrors();
    this.formTarget.set({ group });
  }

  /** Closes the dialog and returns focus to what opened it; `null` skips the focus (the page reloads). */
  private closeForm(target: AliasFormTarget | null): void {
    this.formTarget.set(null);
    this.store.clearFormErrors();
    if (target !== null) {
      this.focusAfterRender(() => {
        this.focusFormOpener(target.group);
      });
    }
  }

  /** The opener's Edit button, or the create button; the panel heading when a reload removed it. */
  private focusFormOpener(group: SkillAliasGroup | null): void {
    if (group === null) {
      this.createButton()?.nativeElement.focus();
      return;
    }
    if (group.status === 'Suggested') {
      const suggestions = this.suggestions();
      if (suggestions?.focusCardAction(group.id, 'edit') === false) {
        suggestions.focusHeading();
      }
      return;
    }
    const panel = this.skillsPanel();
    if (panel?.focusRowAction(group.id, 'edit') === false) {
      panel.focusHeading();
    }
  }

  /** Runs `focus` after the next render; when the page failed to reload, focuses its heading. */
  private focusAfterRender(focus: () => void): void {
    afterNextRender(
      () => {
        if (this.store.loadStatus() === 'failed') {
          this.heading()?.nativeElement.focus();
        } else {
          focus();
        }
      },
      { injector: this.injector },
    );
  }
}
