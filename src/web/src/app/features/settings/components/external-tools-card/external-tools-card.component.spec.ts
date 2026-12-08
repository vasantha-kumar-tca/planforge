import { type ComponentFixture, TestBed } from '@angular/core/testing';
import {
  type ExternalToolServerStatusItem,
  type ExternalToolsStatusResponse,
} from '../../models/external-tools.model';
import { ExternalToolsCardComponent } from './external-tools-card.component';

const reachableServer: ExternalToolServerStatusItem = {
  name: 'MicrosoftLearn',
  displayName: 'Microsoft Learn',
  host: 'learn.microsoft.com',
  isOn: true,
  status: 'Reachable',
  reason: null,
  checkedAt: '2026-12-08T10:00:00Z',
  agents: [
    {
      agentName: 'SolutionArchitect',
      agentDisplayName: 'Solution Architect',
      tools: ['search', 'fetch'],
    },
  ],
  missingTools: ['fetch_more'],
};

const populated: ExternalToolsStatusResponse = { probe: 'Completed', servers: [reachableServer] };

describe('ExternalToolsCardComponent', () => {
  let fixture: ComponentFixture<ExternalToolsCardComponent>;

  function render(
    status: ExternalToolsStatusResponse | null,
    loading = false,
    failed = false,
  ): HTMLElement {
    fixture = TestBed.createComponent(ExternalToolsCardComponent);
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

  it('shows the empty state when no server is configured', () => {
    const element = render({ probe: 'NotConfigured', servers: [] });

    expect(element.querySelector('rm-empty-state')).not.toBeNull();
  });

  it('shows the server, its switch, status, grants and missing tools', () => {
    const text = render(populated).textContent;

    expect(text).toContain('Microsoft Learn');
    expect(text).toContain('On');
    expect(text).toContain('Reachable');
    expect(text).toContain('learn.microsoft.com');
    expect(text).toContain('Solution Architect');
    expect(text).toContain('search, fetch');
    expect(text).toContain('Not offered by the server: fetch_more');
  });

  it('shows a pending server as checking', () => {
    const pending: ExternalToolsStatusResponse = {
      probe: 'Pending',
      servers: [{ ...reachableServer, status: 'Pending', checkedAt: null, missingTools: [] }],
    };

    expect(render(pending).textContent).toContain('Checking…');
  });
});
