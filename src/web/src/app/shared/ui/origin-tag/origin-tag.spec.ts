import { TestBed } from '@angular/core/testing';
import { OriginTagChip, type OriginTag } from './origin-tag';

describe('OriginTagChip', () => {
  async function render(origin: OriginTag): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(OriginTagChip);
    fixture.componentRef.setInput('origin', origin);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it.each([
    ['Mandated', 'Mandated'],
    ['Preferred', 'Preferred'],
    ['PoolAligned', 'Pool-Aligned'],
    ['Recommended', 'Recommended'],
  ] as const)('shows %s as the text "%s"', async (origin, text) => {
    const chip = await render(origin);

    expect(chip.textContent.trim()).toBe(text);
  });

  it('hides its icon from screen readers and cannot take focus', async () => {
    const chip = await render('Mandated');

    expect(chip.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(chip.querySelector('a, button, input, [tabindex]')).toBeNull();
  });
});
