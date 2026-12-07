import { type PlanTask, type PlanVersion } from '../models/plan.model';

/** "Showing {matched} of {total} tasks", both numbers from the API; null while no plan is loaded. */
export function showingOf(plan: PlanVersion | null): { matched: number; total: number } | null {
  return plan === null
    ? null
    : { matched: plan.filter.matchedTaskCount, total: plan.totals.taskCount };
}

/** The whole-plan tasks by ID: a story's `taskIds` look up here. */
export function tasksByIdOf(plan: PlanVersion | null): ReadonlyMap<string, PlanTask> {
  return new Map((plan?.tasks ?? []).map((task) => [task.taskId, task]));
}
