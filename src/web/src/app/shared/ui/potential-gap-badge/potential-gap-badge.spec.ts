import { TestBed } from '@angular/core/testing';
import { PotentialGapBadge } from './potential-gap-badge';

describe('PotentialGapBadge', () => {
  it('says "Potential gap" in text and hides its icon from screen readers', async () => {
    const fixture = TestBed.createComponent(PotentialGapBadge);
    await fixture.whenStable();
    const badge = fixture.nativeElement as HTMLElement;

    expect(badge.textContent.trim()).toBe('Potential gap');
    expect(badge.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(badge.querySelector('a, button, input, [tabindex]')).toBeNull();
  });
});
