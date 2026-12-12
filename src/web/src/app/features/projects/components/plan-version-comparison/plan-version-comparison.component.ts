import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FORMER_MEMBER_NAME } from '../../../../shared/format/former-member-name';
import { Button } from '../../../../shared/ui/button/button';
import { Dialog } from '../../../../shared/ui/dialog/dialog';
import { ErrorState } from '../../../../shared/ui/error-state/error-state';
import { SkeletonRows } from '../../../../shared/ui/skeleton-rows/skeleton-rows';
import { COMPARING_LABEL } from '../../data-access/plan-version-messages';
import {
  assignmentsText,
  riskChangeText,
  signedHours,
  taskHoursText,
  versionLabel,
} from '../../data-access/plan-version-view';
import { type PlanVersionComparison } from '../../models/plan-version.model';

export type ComparisonViewState = 'loading' | 'ready' | 'failed';

/**
 * The difference between two versions, as the API computed it: tasks that changed, hours per
 * person and gaps and risks that appeared or went away. It only formats; it computes nothing.
 */
@Component({
  selector: 'rm-plan-version-comparison',
  imports: [Button, Dialog, ErrorState, SkeletonRows],
  templateUrl: './plan-version-comparison.component.html',
  styleUrl: './plan-version-comparison.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanVersionComparisonComponent {
  readonly open = input(false);
  readonly state = input<ComparisonViewState>('loading');
  readonly comparison = input<PlanVersionComparison | null>(null);
  readonly error = input<string | null>(null);

  readonly retryRequested = output();
  readonly closed = output();

  protected readonly loadingLabel = COMPARING_LABEL;
  protected readonly failedHeading = 'The versions could not be compared.';

  protected readonly heading = computed(() => {
    const comparison = this.comparison();
    return comparison === null
      ? 'Compare versions'
      : `${versionLabel(comparison.fromNumber)} → ${versionLabel(comparison.toNumber).toLowerCase()}`;
  });

  protected readonly tasks = computed(() =>
    (this.comparison()?.tasks ?? []).map((task) => ({
      key: task.taskId,
      label: `${task.taskId} ${task.title}`,
      before: assignmentsText(task.fromAssignments),
      after: assignmentsText(task.toAssignments),
      hours: taskHoursText(task),
    })),
  );
  protected readonly members = computed(() =>
    (this.comparison()?.members ?? []).map((member) => ({
      key: member.memberId,
      name: member.memberName ?? FORMER_MEMBER_NAME,
      before: `${String(member.fromAssignedHours)} h`,
      after: `${String(member.toAssignedHours)} h`,
      difference: signedHours(member.differenceHours),
    })),
  );
  protected readonly added = computed(() =>
    (this.comparison()?.risksAdded ?? []).map((change) => riskChangeText(change)),
  );
  protected readonly removed = computed(() =>
    (this.comparison()?.risksRemoved ?? []).map((change) => riskChangeText(change)),
  );
}
