import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type LoadStatus, SettingsStore } from '../../data-access/settings.store';
import { type ExternalToolsStatusResponse } from '../../models/external-tools.model';
import { type LlmEndpointStatusResponse } from '../../models/llm-endpoints.model';
import { SettingsPageComponent } from './settings-page.component';

describe('SettingsPageComponent', () => {
  const llmLoad = signal<LoadStatus>('loaded');
  const toolsLoad = signal<LoadStatus>('loaded');
  const loadAll = vi.fn(() => Promise.resolve());
  const loadLlm = vi.fn(() => Promise.resolve());
  const loadExternalTools = vi.fn(() => Promise.resolve());
  let fixture: ComponentFixture<SettingsPageComponent>;

  beforeEach(() => {
    llmLoad.set('loaded');
    toolsLoad.set('loaded');
    loadAll.mockClear();
    loadLlm.mockClear();
    loadExternalTools.mockClear();
    const store = {
      llmStatus: signal<LlmEndpointStatusResponse | null>({
        probe: 'NotConfigured',
        endpoints: [],
      }),
      llmLoadStatus: llmLoad,
      externalTools: signal<ExternalToolsStatusResponse | null>({
        probe: 'NotConfigured',
        servers: [],
      }),
      externalToolsLoadStatus: toolsLoad,
      loadAll,
      loadLlm,
      loadExternalTools,
    };
    TestBed.configureTestingModule({ providers: [{ provide: SettingsStore, useValue: store }] });
    fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
  });

  it('loads both cards on init and shows the heading and intro', () => {
    const element = fixture.nativeElement as HTMLElement;

    expect(loadAll).toHaveBeenCalledTimes(1);
    expect(element.querySelector('h1')?.textContent).toContain('Settings');
    expect(element.textContent).toContain(
      'How PlanForge reaches language models and external sources.',
    );
  });

  it('retries only the external tools card and announces the result', async () => {
    toolsLoad.set('failed');
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    toolsLoad.set('failed');
    loadExternalTools.mockImplementationOnce(() => {
      toolsLoad.set('loaded');
      return Promise.resolve();
    });
    element
      .querySelector<HTMLButtonElement>('rm-external-tools-card rm-error-state button')
      ?.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(loadExternalTools).toHaveBeenCalledTimes(1);
    expect(loadLlm).not.toHaveBeenCalled();
    expect(element.querySelector('[role="status"]')?.textContent).toContain(
      'External tools loaded',
    );
    expect(document.activeElement).toBe(element.querySelector('#external-tools-heading'));
  });

  it('retries only the language model card', async () => {
    llmLoad.set('failed');
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    element
      .querySelector<HTMLButtonElement>('rm-llm-endpoints-card rm-error-state button')
      ?.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(loadLlm).toHaveBeenCalledTimes(1);
    expect(loadExternalTools).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(element.querySelector('#llm-endpoints-heading'));
  });
});
