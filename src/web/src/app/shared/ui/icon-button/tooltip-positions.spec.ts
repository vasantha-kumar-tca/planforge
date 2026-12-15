import { TOOLTIP_POSITIONS, TOOLTIP_VIEWPORT_MARGIN_PX } from './tooltip-positions';

describe('TOOLTIP_POSITIONS', () => {
  const summary = TOOLTIP_POSITIONS.map(
    (p) => `${p.overlayY === 'top' ? 'below' : 'above'} ${p.originX}`,
  );

  it('prefers below centred, then below start, then below end', () => {
    expect(summary.slice(0, 3)).toEqual(['below center', 'below start', 'below end']);
  });

  it('falls back to the same three above the button', () => {
    expect(summary.slice(3)).toEqual(['above center', 'above start', 'above end']);
  });

  it('keeps the overlay edge on the origin edge it aligns with', () => {
    for (const position of TOOLTIP_POSITIONS) {
      expect(position.overlayX).toBe(position.originX);
    }
  });

  it('keeps an 8 px margin to the screen edge', () => {
    expect(TOOLTIP_VIEWPORT_MARGIN_PX).toBe(8);
  });
});
