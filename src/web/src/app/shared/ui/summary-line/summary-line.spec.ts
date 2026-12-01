import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SummaryLine } from './summary-line';

@Component({
  imports: [SummaryLine],
  template: `<rm-summary-line>3 gaps · 2 swaps</rm-summary-line>`,
})
class Host {}

describe('SummaryLine', () => {
  it('shows the projected text', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toBe('3 gaps · 2 swaps');
  });
});
