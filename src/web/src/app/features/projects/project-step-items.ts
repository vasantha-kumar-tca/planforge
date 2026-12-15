import { type StepNavItem } from '../../shared/ui/step-nav/step-nav';
import { PROJECT_TAB_LABELS } from './project-tab';
import { type ProjectStepState } from './project-steps';

/** The step navigation of a project: each step with its label, route and status. */
export function stepNavItemsOf(
  projectId: string,
  steps: readonly ProjectStepState[],
): readonly StepNavItem[] {
  return steps.map((step) => ({
    label: PROJECT_TAB_LABELS[step.tab],
    link: `/projects/${projectId}/${step.tab}`,
    state: step.state,
    note:
      step.note === null
        ? undefined
        : { text: step.note.text, icon: step.note.warning ? ('warning' as const) : undefined },
  }));
}
