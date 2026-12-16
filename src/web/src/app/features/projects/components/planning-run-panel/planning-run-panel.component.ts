import {
  ChangeDetectionStrategy,
  Component,
  type ElementRef,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { AgentDraftComponent } from '../agent-draft/agent-draft.component';
import { Button } from '../../../../shared/ui/button/button';
import { ProcessingStatus } from '../../../../shared/ui/processing-status/processing-status';
import { ProgressBar } from '../../../../shared/ui/progress-bar/progress-bar';
import { CLARIFICATION_COPY, NOT_RESUMABLE_MESSAGE } from '../../data-access/planning-messages';
import { type PlanningBusy, type StreamState } from '../../data-access/planning-run.store';
import { type ExternalCall, type PlanningRun } from '../../models/planning.model';
import { planningScopeLine } from '../../planning-scope-line';
import { ExternalCallLinesComponent } from '../external-call-lines/external-call-lines.component';
import { RunWarningsComponent } from '../run-warnings/run-warnings.component';

const SCOPE_LABEL = 'Checking the documents describe one product to build';
const COUNTING_PARTS_TEXT = 'Counting the document parts…';

const STREAM_TEXT: Readonly<Record<StreamState, string>> = {
  live: 'Live updates on.',
  reconnecting: 'Reconnecting to live progress…',
  lost: 'Live progress lost. The run is still going.',
};

/**
 * What the latest run is doing while it runs, and what to do when it failed or is an old run
 * without a blueprint. The heading takes focus when the page moves it here.
 */
@Component({
  selector: 'rm-planning-run-panel',
  imports: [
    AgentDraftComponent,
    Button,
    ExternalCallLinesComponent,
    ProcessingStatus,
    ProgressBar,
    RouterLink,
    RunWarningsComponent,
  ],
  templateUrl: './planning-run-panel.component.html',
  styleUrl: './planning-run-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanningRunPanelComponent {
  readonly run = input.required<PlanningRun>();
  readonly streamState = input<StreamState>('live');
  /** The draft text of the running stage; shown inside the step, never as a result. */
  readonly draftLines = input<readonly string[]>([]);
  /** The external calls of the running stage; shown under that stage's draft. */
  readonly externalCalls = input<readonly ExternalCall[]>([]);
  readonly busy = input<PlanningBusy | null>(null);
  readonly error = input<string | null>(null);
  /** The API said this run cannot be resumed. */
  readonly notResumable = input(false);
  readonly retryRequested = output();
  readonly startNewRequested = output();
  readonly refreshRequested = output();

  protected readonly notResumableMessage = NOT_RESUMABLE_MESSAGE;
  protected readonly reviewerLabel = 'Gap & Risk Reviewer';
  protected readonly leaveNote = 'You can leave this page; planning keeps running.';
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  protected readonly scopeLine = computed(() => planningScopeLine(this.run().scope));
  protected readonly clarificationCopy = computed(
    () => CLARIFICATION_COPY[this.run().clarification?.reason ?? 'NotBuildable'],
  );
  protected readonly applying = computed(() => this.run().stage === 'ApplyingDecision');
  /** After approval the list is about tasks: the blueprint is done, then tasks, then people. */
  protected readonly taskPhase = computed(() => {
    const { stage } = this.run();
    return (
      stage === 'DecomposingTasks' || stage === 'AllocatingCapacity' || stage === 'ReviewingRisks'
    );
  });
  protected readonly decomposing = computed(() => this.run().stage === 'DecomposingTasks');
  protected readonly allocating = computed(() => this.run().stage === 'AllocatingCapacity');
  protected readonly reviewing = computed(() => this.run().stage === 'ReviewingRisks');
  protected readonly decomposeKind = computed(() => (this.decomposing() ? 'running' : 'done'));
  protected readonly allocateKind = computed(() => {
    if (this.decomposing()) {
      return 'waiting';
    }
    return this.allocating() ? 'running' : 'done';
  });
  protected readonly reviewKind = computed(() => (this.reviewing() ? 'running' : 'waiting'));
  protected readonly decomposeLabel = computed(() =>
    this.decomposing() ? 'Breaking the work into tasks…' : 'Breaking the work into tasks',
  );
  protected readonly allocateLabel = computed(() =>
    this.allocating() ? 'Assigning people within capacity…' : 'Assigning people within capacity',
  );
  protected readonly reviewLabel = computed(() =>
    this.reviewing() ? 'Reviewing gaps and risks…' : 'Reviewing gaps and risks',
  );
  protected readonly designing = computed(() => this.run().stage === 'DesigningBlueprint');
  protected readonly checkingScope = computed(() => this.run().stage === 'CheckingScope');
  protected readonly scopeKind = computed(() => (this.checkingScope() ? 'running' : 'done'));
  protected readonly scopeLabel = computed(() =>
    this.checkingScope() ? `${SCOPE_LABEL}…` : SCOPE_LABEL,
  );
  protected readonly analysisKind = computed(() => {
    if (this.checkingScope()) {
      return 'waiting';
    }
    return this.designing() ? 'done' : 'running';
  });
  protected readonly designKind = computed(() => (this.designing() ? 'running' : 'waiting'));
  protected readonly hasTotal = computed(() => this.run().chunkTotal > 0);
  protected readonly analysisDetail = computed(() => {
    if (this.checkingScope()) {
      return null;
    }
    const { chunksAnalysed, chunkTotal } = this.run();
    return chunkTotal > 0
      ? `${String(chunksAnalysed)} of ${String(chunkTotal)} parts`
      : COUNTING_PARTS_TEXT;
  });
  protected readonly streamText = computed(() => STREAM_TEXT[this.streamState()]);
  protected readonly canRetry = computed(() => {
    const { canRetry, failure } = this.run();
    return canRetry && failure?.code !== 'CheckpointNotResumable' && !this.notResumable();
  });

  focusHeading(): void {
    this.heading()?.nativeElement.focus();
  }
}
