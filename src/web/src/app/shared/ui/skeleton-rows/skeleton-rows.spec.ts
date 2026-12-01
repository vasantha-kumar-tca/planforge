import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { SkeletonRows } from './skeleton-rows';

describe('SkeletonRows', () => {
  let fixture: ComponentFixture<SkeletonRows>;
  let element: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(SkeletonRows);
    element = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  it('draws five rows by default and as many as asked', async () => {
    expect(element.querySelectorAll('.row')).toHaveLength(5);

    fixture.componentRef.setInput('count', 3);
    await fixture.whenStable();

    expect(element.querySelectorAll('.row')).toHaveLength(3);
  });

  it('announces what is loading as a status and hides the bars', async () => {
    fixture.componentRef.setInput('label', 'Loading projects');
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Loading projects');
    expect(element.querySelector('.rows')?.getAttribute('aria-hidden')).toBe('true');
  });
});
