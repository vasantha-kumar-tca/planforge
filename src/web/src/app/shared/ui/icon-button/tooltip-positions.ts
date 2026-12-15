import type { ConnectedPosition } from '@angular/cdk/overlay';

/** The space kept between a tooltip and the screen edge: `--space-2` (0.5rem) at 16 px. */
export const TOOLTIP_VIEWPORT_MARGIN_PX = 8;

const below = { originY: 'bottom', overlayY: 'top' } as const;
const above = { originY: 'top', overlayY: 'bottom' } as const;

/**
 * Where an icon button tooltip opens, in order of preference: below the button centred, then
 * below with the left edges aligned, then below with the right edges aligned, then the same three
 * above. The first position that fits the screen wins. There is no offset: the gap between button
 * and text is the tooltip's own transparent hit area, so the pointer can travel onto it.
 */
export const TOOLTIP_POSITIONS: ConnectedPosition[] = [
  { ...below, originX: 'center', overlayX: 'center' },
  { ...below, originX: 'start', overlayX: 'start' },
  { ...below, originX: 'end', overlayX: 'end' },
  { ...above, originX: 'center', overlayX: 'center' },
  { ...above, originX: 'start', overlayX: 'start' },
  { ...above, originX: 'end', overlayX: 'end' },
];
