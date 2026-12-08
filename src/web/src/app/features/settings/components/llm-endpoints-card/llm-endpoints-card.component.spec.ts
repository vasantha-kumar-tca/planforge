import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type LlmEndpointStatusResponse } from '../../models/llm-endpoints.model';
import { LlmEndpointsCardComponent } from './llm-endpoints-card.component';

const populated: LlmEndpointStatusResponse = {
  probe: 'Completed',
  endpoints: [
    {
      profile: 'Default',
      endpoint: 'litellm',
      model: 'gpt-x',
      status: 'Reachable',
      failureKind: null,
      httpStatusCode: null,
      reason: null,
      checkedAt: '2026-12-08T10:00:00Z',
      durationMilliseconds: 120,
    },
    {
      profile: 'Backup',
      endpoint: 'ollama',
      model: 'llama',
      status: 'Unreachable',
      failureKind: 'Refused',
      httpStatusCode: null,
      reason: 'The endpoint refused the connection.',
      checkedAt: null,
      durationMilliseconds: null,
    },
  ],
};

describe('LlmEndpointsCardComponent', () => {
  let fixture: ComponentFixture<LlmEndpointsCardComponent>;

  function render(
    status: LlmEndpointStatusResponse | null,
    loading = false,
    failed = false,
  ): HTMLElement {
    fixture = TestBed.createComponent(LlmEndpointsCardComponent);
    fixture.componentRef.setInput('status', status);
    fixture.componentRef.setInput('loading', loading);
    fixture.componentRef.setInput('failed', failed);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the loading state', () => {
    expect(render(null, true).querySelector('rm-loading-state')).not.toBeNull();
  });

  it('shows the error state and emits retry', () => {
    const element = render(null, false, true);
    let retries = 0;
    fixture.componentInstance.retry.subscribe(() => retries++);

    element.querySelector<HTMLButtonElement>('rm-error-state button')?.click();

    expect(retries).toBe(1);
  });

  it('shows the empty state when no endpoint is configured', () => {
    const element = render({ probe: 'NotConfigured', endpoints: [] });

    expect(element.querySelector('rm-empty-state')).not.toBeNull();
  });

  it('lists each profile with its status and reason', () => {
    const element = render(populated);

    const rows = element.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Default');
    expect(rows[0].textContent).toContain('Reachable');
    expect(rows[1].textContent).toContain('Unreachable');
    expect(rows[1].textContent).toContain('The endpoint refused the connection.');
  });
});
