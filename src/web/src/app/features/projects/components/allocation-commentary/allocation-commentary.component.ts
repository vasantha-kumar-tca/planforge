import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Button } from '../../../../shared/ui/button/button';
import { Icon } from '../../../../shared/ui/icon/icon';
import { ProcessingStatus } from '../../../../shared/ui/processing-status/processing-status';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { AgentDraftComponent } from '../agent-draft/agent-draft.component';
import { type ApplyError } from '../../data-access/plan-store-state';
import { type RejectedView, type SuggestionView } from '../../data-access/commentary-view';
import {
  type CommentaryUnavailableReason,
  type CommentaryViewState,
} from '../../models/plan.model';

/** `region` sits above the tree; `row` is the one tappable line on a narrow screen; `sheet` is the body inside the sheet. */
export type CommentaryLayout = 'region' | 'row' | 'sheet';

const INTRO = 'Checked against capacity and skills. Text written by the Resource Matcher (AI).';
const FILTER_SENTENCE = 'Suggestions cover the whole plan, not only the filtered tasks.';

/**
 * The suggestions the Resource Matcher made for the plan on screen, and the ones the capacity and
 * skill checks refused. It shows what it is given and asks for changes through its outputs; it
 * words nothing and decides nothing.
 */
@Component({
  selector: 'rm-allocation-commentary',
  imports: [AgentDraftComponent, Button, Icon, ProcessingStatus],
  templateUrl: './allocation-commentary.component.html',
  styleUrl: './allocation-commentary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AllocationCommentaryComponent {
  readonly layout = input<CommentaryLayout>('region');
  readonly viewState = input.required<CommentaryViewState>();
  readonly unavailableReason = input<CommentaryUnavailableReason | null>(null);
  /** The explanations written so far while the matcher works: a draft the answer replaces. */
  readonly draftLines = input<readonly string[]>([]);
  readonly suggestions = input<readonly SuggestionView[]>([]);
  readonly rejected = input<readonly RejectedView[]>([]);
  readonly applyingId = input<string | null>(null);
  /** Any plan write is in flight: every Apply is unavailable. */
  readonly writeInFlight = input(false);
  readonly applyError = input<ApplyError | null>(null);
  readonly filtersOn = input(false);
  readonly expanded = input(true);
  readonly rejectedExpanded = input(false);

  readonly applyRequested = output<string>();
  readonly retryRequested = output();
  readonly expandedChange = output<boolean>();
  readonly rejectedExpandedChange = output<boolean>();
  readonly openRequested = output();

  protected readonly headingId = nextUniqueId('rm-commentary-heading');
  protected readonly bodyId = nextUniqueId('rm-commentary-body');
  protected readonly rejectedId = nextUniqueId('rm-commentary-rejected');
  protected readonly intro = INTRO;
  protected readonly filterSentence = FILTER_SENTENCE;

  private readonly disclosure = viewChild<ElementRef<HTMLButtonElement>>('disclosure');
  private readonly rowButton = viewChild<ElementRef<HTMLButtonElement>>('rowButton');
  private readonly sheetSection = viewChild<ElementRef<HTMLElement>>('sheetSection');

  /** "Suggestions (2)"; the count is left out until the answer is here. */
  protected readonly headingText = computed(() =>
    this.viewState() === 'ready'
      ? `Suggestions (${String(this.suggestions().length)})`
      : 'Suggestions',
  );
  protected readonly isReady = computed(() => this.viewState() === 'ready');
  protected readonly hasSuggestions = computed(() => this.suggestions().length > 0);
  protected readonly hasRejected = computed(() => this.rejected().length > 0);
  protected readonly isBodyShown = computed(() => this.layout() === 'sheet' || this.expanded());

  /** After an apply or a retry the control that was pressed is gone: focus goes to the disclosure (the sheet in a sheet). */
  focusDisclosure(): void {
    (this.disclosure() ?? this.rowButton() ?? this.sheetSection())?.nativeElement.focus();
  }

  protected errorFor(id: string): string | null {
    const error = this.applyError();
    return error?.suggestionId === id ? error.message : null;
  }
}
