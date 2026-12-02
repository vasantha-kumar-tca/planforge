/** What every tab page offers the frame: a heading that takes focus when the tab is switched to. */
export interface ProjectTabPage {
  focusHeading(): void;
}

export function isProjectTabPage(page: unknown): page is ProjectTabPage {
  return (
    typeof page === 'object' &&
    page !== null &&
    'focusHeading' in page &&
    typeof page.focusHeading === 'function'
  );
}
