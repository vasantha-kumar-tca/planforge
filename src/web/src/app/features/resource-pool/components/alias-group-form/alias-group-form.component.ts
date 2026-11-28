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
  signal,
  untracked,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import {
  ErrorSummary,
  type ErrorSummaryItem,
} from '../../../../shared/ui/error-summary/error-summary';
import { describedByOf, errorIdOf, hintIdOf } from '../../../../shared/ui/field-shell/field-shell';
import { TextField } from '../../../../shared/ui/text-field/text-field';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type FieldErrors } from '../../data-access/models/field-errors.model';
import { type SkillAliasGroup, type SkillAliasGroupRequest } from '../../models/skill-alias.model';
import {
  ALIASES_KEY,
  CANONICAL_NAME_KEY,
  aliasAddButtonIdOf,
  aliasErrorKey,
  aliasFieldIdOf,
  buildSummaryItems,
  canonicalNameFieldIdOf,
  isAliasRowKey,
  rowErrorsOf,
} from './alias-group-form-errors';

export type AliasGroupFormMode = 'create' | 'edit';

interface AliasRowView {
  readonly legend: string;
  readonly removeLabel: string;
  readonly value: string;
  readonly fieldId: string;
  readonly errors: readonly string[];
}

const CREATE_INTRO = 'A group you create here is confirmed at once and counts straight away.';
const SUGGESTION_INTRO = 'Saving keeps it as a suggestion. Confirm it afterwards to make it count.';
const CONFIRMED_INTRO = 'Changes count straight away.';

/**
 * The create and edit dialog for an alias group. It owns only the draft while it is open and makes
 * no check of its own: the API's messages (too many aliases, duplicates, overlap) come in through
 * `fieldErrors` and `formError` and are shown as sent. The page creates it when the dialog opens
 * and destroys it when the dialog closes.
 */
@Component({
  selector: 'rm-alias-group-form',
  imports: [Button, Dialog, ErrorSummary, TextField],
  templateUrl: './alias-group-form.component.html',
  styleUrl: './alias-group-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AliasGroupFormComponent {
  readonly mode = input.required<AliasGroupFormMode>();
  /** The group to start from in edit mode; null when creating. */
  readonly group = input<SkillAliasGroup | null>(null);
  /** Skill names to offer while typing: the pool's names and aliases. Free text is still allowed. */
  readonly poolSkillNames = input<readonly string[]>([]);
  /** The API's `errors` for the last save, keyed as the API sends them. */
  readonly fieldErrors = input<FieldErrors>({});
  /** A message for a failed save that has no field (a 409 or a failed request). */
  readonly formError = input<string | null>(null);
  /** The group was deleted meanwhile: the form is replaced by a message and Close. */
  readonly groupGone = input(false);
  readonly saving = input(false);
  readonly submitted = output<SkillAliasGroupRequest>();
  readonly cancelled = output();
  /** The `errors` key of a field the user changed, so its message can be dropped. */
  readonly fieldEdited = output<string>();

  protected readonly formId = nextUniqueId('rm-alias-form');
  protected readonly introId = `${this.formId}-intro`;
  protected readonly datalistId = `${this.formId}-skills`;
  protected readonly nameFieldId = canonicalNameFieldIdOf(this.formId);
  protected readonly addButtonId = aliasAddButtonIdOf(this.formId);
  protected readonly aliasesGroupId = `${this.formId}-aliases`;
  protected readonly aliasesHintId = hintIdOf(this.aliasesGroupId);
  protected readonly aliasesErrorId = errorIdOf(this.aliasesGroupId);

  protected readonly title = computed(() => {
    const group = this.group();
    if (this.mode() === 'create' || group === null) {
      return 'Create alias group';
    }
    return group.status === 'Suggested'
      ? `Edit suggestion ${group.canonicalName}`
      : `Edit alias group ${group.canonicalName}`;
  });
  protected readonly intro = computed(() => {
    if (this.mode() === 'create') {
      return CREATE_INTRO;
    }
    return this.group()?.status === 'Suggested' ? SUGGESTION_INTRO : CONFIRMED_INTRO;
  });
  protected readonly submitLabel = computed(() =>
    this.mode() === 'create' ? 'Create group' : 'Save',
  );

  protected readonly canonicalName = linkedSignal(() => this.group()?.canonicalName ?? '');
  protected readonly aliases = linkedSignal<readonly string[]>(() => this.group()?.aliases ?? ['']);

  protected readonly nameErrors = computed(() => this.fieldErrors()[CANONICAL_NAME_KEY] ?? []);
  protected readonly aliasesErrors = computed(() => this.fieldErrors()[ALIASES_KEY] ?? []);
  protected readonly aliasesDescribedBy = computed(() =>
    describedByOf(this.aliasesGroupId, true, this.aliasesErrors().length > 0),
  );
  protected readonly rows = computed<readonly AliasRowView[]>(() => {
    const rowErrors = rowErrorsOf(this.fieldErrors(), this.aliases().length);
    return this.aliases().map((value, index) => ({
      legend: `Alias ${String(index + 1)}`,
      removeLabel: `Remove alias ${String(index + 1)}`,
      value,
      fieldId: aliasFieldIdOf(this.formId, index),
      errors: rowErrors.at(index) ?? [],
    }));
  });

  /** The summary keeps its items until the next Save, even after a field's message is dropped. */
  protected readonly summaryItems = signal<readonly ErrorSummaryItem[]>([]);

  private readonly injector = inject(Injector);
  private readonly nameField = viewChild.required<TextField>('nameField');
  private readonly aliasFields = viewChildren('aliasField', { read: TextField });
  private readonly addButton = viewChild<string, ElementRef<HTMLButtonElement>>('addButton', {
    read: ElementRef,
  });
  private readonly summary = viewChild(ErrorSummary);
  private readonly closeButton = viewChild<string, ElementRef<HTMLButtonElement>>('closeButton', {
    read: ElementRef,
  });
  private wasSaving = false;

  constructor() {
    afterNextRender(
      () => {
        this.nameField().focus();
      },
      { injector: this.injector },
    );
    effect(() => {
      const saving = this.saving();
      untracked(() => {
        if (this.wasSaving && !saving) {
          this.showFailureSummary();
        }
        this.wasSaving = saving;
      });
    });
    effect(() => {
      if (this.groupGone()) {
        afterNextRender(() => this.closeButton()?.nativeElement.focus(), {
          injector: this.injector,
        });
      }
    });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.saving()) {
      return;
    }
    this.submitted.emit({ canonicalName: this.canonicalName(), aliases: this.aliases() });
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }

  protected editCanonicalName(value: string): void {
    this.canonicalName.set(value);
    this.markEdited(CANONICAL_NAME_KEY);
  }

  protected editAlias(index: number, value: string): void {
    this.aliases.update((aliases) =>
      aliases.map((alias, position) => (position === index ? value : alias)),
    );
    this.markEdited(aliasErrorKey(index));
  }

  protected addAlias(): void {
    this.aliases.update((aliases) => [...aliases, '']);
    this.markEdited(ALIASES_KEY);
    afterNextRender(() => this.aliasFields().at(-1)?.focus(), { injector: this.injector });
  }

  /** Row numbers shift, so every message that names a row is out of date. */
  protected removeAlias(index: number): void {
    this.aliases.update((aliases) => aliases.filter((_, position) => position !== index));
    for (const key of Object.keys(this.fieldErrors()).filter(isAliasRowKey)) {
      this.markEdited(key);
    }
    afterNextRender(
      () => {
        this.focusAfterRemoval(index);
      },
      { injector: this.injector },
    );
  }

  private focusAfterRemoval(removedIndex: number): void {
    const fields = this.aliasFields();
    if (fields.length === 0) {
      this.addButton()?.nativeElement.focus();
      return;
    }
    fields[Math.min(removedIndex, fields.length - 1)]?.focus();
  }

  private markEdited(key: string): void {
    if (key in this.fieldErrors()) {
      this.fieldEdited.emit(key);
    }
  }

  private showFailureSummary(): void {
    const items = buildSummaryItems(
      this.fieldErrors(),
      this.aliases().length,
      this.formError(),
      this.formId,
    );
    this.summaryItems.set(items);
    if (items.length > 0) {
      afterNextRender(() => this.summary()?.focus(), { injector: this.injector });
    }
  }
}
