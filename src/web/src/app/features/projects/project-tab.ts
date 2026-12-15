/** The three sections of one project; each is a child route of the project frame. */
export type ProjectTab = 'documents' | 'blueprint' | 'plan';

export const PROJECT_TABS: readonly ProjectTab[] = ['documents', 'blueprint', 'plan'];

/** What the title and the step navigation call each section; Requirements keeps the `documents` route. */
export const PROJECT_TAB_LABELS: Readonly<Record<ProjectTab, string>> = {
  documents: 'Requirements',
  blueprint: 'Blueprint',
  plan: 'Plan',
};

/** The tab a URL shows, or null when it is not one of the project's sections. */
export function activeTabOf(url: string): ProjectTab | null {
  const path = url.split(/[?#]/, 1)[0] ?? '';
  const last = path
    .split('/')
    .filter((segment) => segment !== '')
    .at(-1);
  return PROJECT_TABS.find((tab) => tab === last) ?? null;
}
