// What the Resource Pool stores report to the page, so it can close dialogs and move focus.

export type LoadStatus = 'idle' | 'loading' | 'loaded' | 'failed';

/** What happened to a save: the page closes the form only when it was saved. */
export type SaveOutcome = 'saved' | 'notSaved';

/** What happened to a delete: the page moves focus differently for each. */
export type DeleteOutcome = 'deleted' | 'alreadyGone' | 'failed';
