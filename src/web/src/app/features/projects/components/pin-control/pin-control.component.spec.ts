import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { PinControlComponent } from './pin-control.component';

describe('PinControlComponent', () => {
  let fixture: ComponentFixture<PinControlComponent>;

  function setUp(inputs: { pinned: boolean; unpinning?: boolean; unavailable?: boolean }): void {
    fixture = TestBed.createComponent(PinControlComponent);
    fixture.componentRef.setInput('pinned', inputs.pinned);
    fixture.componentRef.setInput('unpinning', inputs.unpinning ?? false);
    fixture.componentRef.setInput('unavailable', inputs.unavailable ?? false);
    fixture.detectChanges();
  }

  function buttons(): HTMLButtonElement[] {
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')];
  }

  it('offers only "Pin to a person" for a task that is not pinned', () => {
    setUp({ pinned: false });

    expect(buttons().map((button) => button.textContent.trim())).toEqual(['Pin to a person']);
  });

  it('offers "Change pin" and "Unpin" for a pinned task', () => {
    setUp({ pinned: true });

    expect(buttons().map((button) => button.textContent.trim())).toEqual(['Change pin', 'Unpin']);
  });

  it('emits what was asked for', () => {
    setUp({ pinned: true });
    const pinRequested = vi.fn();
    const unpinRequested = vi.fn();
    fixture.componentInstance.pinRequested.subscribe(pinRequested);
    fixture.componentInstance.unpinRequested.subscribe(unpinRequested);

    buttons()[0]?.click();
    buttons()[1]?.click();

    expect(pinRequested).toHaveBeenCalledTimes(1);
    expect(unpinRequested).toHaveBeenCalledTimes(1);
  });

  it('marks both buttons unavailable while a write is in flight', () => {
    setUp({ pinned: true, unavailable: true });

    expect(buttons().map((button) => button.getAttribute('aria-disabled'))).toEqual([
      'true',
      'true',
    ]);
  });

  it('says it is unpinning and moves focus to the Pin button on request', () => {
    setUp({ pinned: true, unpinning: true });

    expect(buttons()[1]?.textContent).toContain('Unpinning');
    fixture.componentInstance.focusPinButton();
    expect(document.activeElement).toBe(buttons()[0]);
  });
});
