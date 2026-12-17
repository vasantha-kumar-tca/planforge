import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { DiagramIconComponent } from './diagram-icon.component';

describe('DiagramIconComponent', () => {
  function show(name: string, size?: number): HTMLElement {
    const fixture: ComponentFixture<DiagramIconComponent> =
      TestBed.createComponent(DiagramIconComponent);
    fixture.componentRef.setInput('name', name);
    if (size !== undefined) {
      fixture.componentRef.setInput('size', size);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('draws an origin icon hidden from assistive technology', () => {
    const svg = show('Mandated').querySelector('svg');

    expect(svg?.getAttribute('aria-hidden')).toBe('true');
    expect(svg?.getAttribute('width')).toBe('16');
    expect(svg?.querySelector('rect')).not.toBeNull();
  });

  it('draws the person filled and the gap warning as an outline', () => {
    expect(show('Person').querySelector('svg')?.classList.contains('is-filled')).toBe(true);
    expect(show('Gap').querySelector('svg')?.classList.contains('is-filled')).toBe(false);
  });

  it('draws a generic icon of a kind and a plain box for an unknown name', () => {
    expect(show('Database', 22).querySelector('svg ellipse')).not.toBeNull();
    expect(show('Unheard of').querySelector('svg rect')).not.toBeNull();
  });
});
