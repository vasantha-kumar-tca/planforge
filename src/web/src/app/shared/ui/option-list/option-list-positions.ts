import type { ConnectedPosition } from '@angular/cdk/overlay';

/** The gap between a field and its opened option list: `--space-1` (0.25rem) at 16 px. */
const OPTION_LIST_GAP_PX = 4;

/**
 * Where an option list opens, shared by the select and combobox fields: below the field, left
 * edges aligned; when there is no room below, above it.
 */
export const OPTION_LIST_POSITIONS: ConnectedPosition[] = [
  {
    originX: 'start',
    originY: 'bottom',
    overlayX: 'start',
    overlayY: 'top',
    offsetY: OPTION_LIST_GAP_PX,
  },
  {
    originX: 'start',
    originY: 'top',
    overlayX: 'start',
    overlayY: 'bottom',
    offsetY: -OPTION_LIST_GAP_PX,
  },
];
