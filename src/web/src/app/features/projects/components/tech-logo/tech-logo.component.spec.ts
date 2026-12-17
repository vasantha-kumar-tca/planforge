import { TestBed, type ComponentFixture } from '@angular/core/testing';
import { TechLogoComponent } from './tech-logo.component';

describe('TechLogoComponent', () => {
  let fixture: ComponentFixture<TechLogoComponent>;

  function show(technology: string, fallback: string | null, size = 40): void {
    fixture = TestBed.createComponent(TechLogoComponent);
    fixture.componentRef.setInput('technology', technology);
    fixture.componentRef.setInput('fallback', fallback);
    fixture.componentRef.setInput('size', size);
    fixture.detectChanges();
  }

  function svg(): SVGElement {
    const element = (fixture.nativeElement as HTMLElement).querySelector('svg');
    if (element === null) {
      throw new Error('The logo has no svg.');
    }
    return element;
  }

  it('draws the brand mark of a known technology, hidden from assistive technology', () => {
    show('Angular', 'WebApp');
    expect(svg().getAttribute('aria-hidden')).toBe('true');
    expect(svg().getAttribute('viewBox')).toBe('0 0 24 24');
    expect(svg().getAttribute('width')).toBe('40');
    expect(svg().querySelector('g')?.getAttribute('fill')).toBe('#0F0F11');
    expect(svg().querySelector('path')).not.toBeNull();
    expect(svg().classList.contains('is-generic')).toBe(false);
  });

  it('keeps the colours of Azure art', () => {
    show('Azure Functions', 'Service');
    expect(svg().getAttribute('viewBox')).toBe('0 0 18 18');
    expect(svg().querySelector('g')?.hasAttribute('fill')).toBe(false);
  });

  it('draws the generic icon, a little smaller, when there is no logo', () => {
    show('Bicep', 'Database', 40);
    expect(svg().classList.contains('is-generic')).toBe(true);
    expect(svg().getAttribute('width')).toBe('34');
    expect(svg().querySelector('ellipse')).not.toBeNull();
  });
});
