// What the projects stores report to the pages, so they can close dialogs and move focus.

export type LoadStatus = 'idle' | 'loading' | 'loaded' | 'failed' | 'notFound';

/** What happened to a save: the page closes the form only when it was saved. */
export type SaveOutcome = 'saved' | 'notSaved';

/** What happened to a delete: the page moves focus differently for each. */
export type DeleteOutcome = 'deleted' | 'alreadyGone' | 'failed';

/** How one upload or paste ended. `cancelled` means the person stopped it. */
export type UploadOutcome = 'accepted' | 'rejected' | 'failed' | 'cancelled';
