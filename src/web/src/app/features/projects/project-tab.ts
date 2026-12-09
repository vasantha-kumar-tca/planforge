import { type PlanningRunStatus } from './models/planning.model';

/** The three sections of one project; each is a child route of the project frame. */
export type ProjectTab = 'documents' | 'blueprint' | 'plan';

export const PROJECT_TABS: readonly ProjectTab[] = ['documents', 'blueprint', 'plan'];

/** What the title and the tab bar call each section. */
export const PROJECT_TAB_LABELS: Readonly<Record<ProjectTab, string>> = {
  documents: 'Documents',
  blueprint: 'Blueprint',
  plan: 'Plan',
};

/**
 * Where a project opens: the blueprint when it waits for review, the plan when there is one,
 * the documents otherwise (also when the documents need more detail). `null` stands for "no run yet" and for a run that could not be read.
 */
export function defaultTabFor(status: PlanningRunStatus | null): ProjectTab {
  if (status === 'AwaitingBlueprintReview') {
    return 'blueprint';
  }
  return status === 'PlanReady' ? 'plan' : 'documents';
}

/** The tab a URL shows, or null when it is not one of the project's sections. */
export function activeTabOf(url: string): ProjectTab | null {
  const path = url.split(/[?#]/, 1)[0] ?? '';
  const last = path
    .split('/')
    .filter((segment) => segment !== '')
    .at(-1);
  return PROJECT_TABS.find((tab) => tab === last) ?? null;
}
