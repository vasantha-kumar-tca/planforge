import { TestBed } from '@angular/core/testing';
import { ExternalSourceBadge } from './external-source-badge';

describe('ExternalSourceBadge', () => {
  it('says where the fact came from and hides itself from assistive technology', async () => {
    const fixture = TestBed.createComponent(ExternalSourceBadge);
    fixture.componentRef.setInput('source', 'Microsoft Learn');
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toBe('External · Microsoft Learn');
    expect(element.getAttribute('aria-hidden')).toBe('true');
  });
});
