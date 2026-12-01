import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../testing/dom.testing';
import { ProgressBar } from './progress-bar';

describe('ProgressBar', () => {
  let fixture: ComponentFixture<ProgressBar>;

  async function render(value: number, max?: number): Promise<HTMLProgressElement> {
    fixture = TestBed.createComponent(ProgressBar);
    fixture.componentRef.setInput('value', value);
    if (max !== undefined) {
      fixture.componentRef.setInput('max', max);
    }
    fixture.componentRef.setInput('label', 'Upload progress for plan.md');
    await fixture.whenStable();
    return requireElement(fixture.nativeElement as HTMLElement, 'progress', HTMLProgressElement);
  }

  it('is a named native progress element', async () => {
    const bar = await render(40);

    expect(bar.value).toBe(40);
    expect(bar.max).toBe(100);
    expect(bar.getAttribute('aria-label')).toBe('Upload progress for plan.md');
  });

  it('keeps the value between 0 and 100', async () => {
    expect((await render(140)).value).toBe(100);
    expect((await render(-5)).value).toBe(0);
  });

  it('measures against max when one is given', async () => {
    const bar = await render(3, 10);

    expect(bar.max).toBe(10);
    expect(bar.value).toBe(3);
    expect((await render(14, 10)).value).toBe(10);
  });
});
