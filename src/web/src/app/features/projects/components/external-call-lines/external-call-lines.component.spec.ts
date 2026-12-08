import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type ExternalCall } from '../../models/planning.model';
import { externalCall } from '../../testing/planning.testing';
import { ExternalCallLinesComponent } from './external-call-lines.component';

describe('ExternalCallLinesComponent', () => {
  async function render(calls: readonly ExternalCall[]): Promise<HTMLElement> {
    const fixture: ComponentFixture<ExternalCallLinesComponent> = TestBed.createComponent(
      ExternalCallLinesComponent,
    );
    fixture.componentRef.setInput('calls', calls);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('draws nothing when there are no calls', async () => {
    const element = await render([]);

    expect(element.querySelector('ul')).toBeNull();
    expect(element.textContent.trim()).toBe('');
  });

  it('lists one line per call under an "External calls" label', async () => {
    const element = await render([
      externalCall({ callNumber: 1, status: 'Done' }),
      externalCall({
        callNumber: 2,
        status: 'Refused',
        refusal: 'UrlNotAllowed',
        target: 'example.com',
      }),
    ]);

    expect(element.querySelector('h4')?.textContent).toBe('External calls');
    const lines = element.querySelectorAll('li');
    expect(lines).toHaveLength(2);
    expect(lines[0].textContent).toContain('searched Microsoft Learn');
    expect(lines[1].textContent).toContain(
      'Refused: Solution Architect, Microsoft Learn: host not allowed',
    );
  });

  it('is not a live region and its lines are not focusable', async () => {
    const element = await render([externalCall()]);

    expect(element.querySelector('[aria-live], [role="status"], [role="alert"]')).toBeNull();
    expect(element.querySelector('[tabindex]')).toBeNull();
  });
});
