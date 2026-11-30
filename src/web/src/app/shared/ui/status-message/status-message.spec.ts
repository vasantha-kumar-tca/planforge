import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { StatusMessage } from './status-message';

describe('StatusMessage', () => {
  let fixture: ComponentFixture<StatusMessage>;

  function region(): HTMLElement | null {
    return (fixture.nativeElement as HTMLElement).querySelector('[role="status"]');
  }

  beforeEach(async () => {
    fixture = TestBed.createComponent(StatusMessage);
    await fixture.whenStable();
  });

  it('renders an empty polite status region from the first render', () => {
    expect(region()).not.toBeNull();
    expect(region()?.textContent.trim()).toBe('');
  });

  it('puts the message text inside the region', async () => {
    fixture.componentRef.setInput('message', 'Added Rahul Mehta to the resource pool.');
    await fixture.whenStable();

    expect(region()?.textContent.trim()).toBe('Added Rahul Mehta to the resource pool.');
  });

  it('keeps the same region element when the message appears and is cleared', async () => {
    const before = region();

    fixture.componentRef.setInput('message', 'Saved.');
    await fixture.whenStable();
    const during = region();
    fixture.componentRef.setInput('message', null);
    await fixture.whenStable();

    expect(during).toBe(before);
    expect(region()).toBe(before);
    expect(region()?.textContent.trim()).toBe('');
  });

  it('marks its icon as decorative', async () => {
    fixture.componentRef.setInput('message', 'Saved.');
    await fixture.whenStable();

    expect(region()?.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('is only visual when the owner announces the text itself', async () => {
    fixture.componentRef.setInput('announce', false);
    fixture.componentRef.setInput('message', 'Saved.');
    await fixture.whenStable();

    expect(region()).toBeNull();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Saved.');
  });
});
