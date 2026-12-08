import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { type ExternalToolsStatusResponse } from '../models/external-tools.model';
import { type LlmEndpointStatusResponse } from '../models/llm-endpoints.model';
import { SettingsApiService } from './settings-api.service';
import { SettingsStore } from './settings.store';

const llm: LlmEndpointStatusResponse = { probe: 'Completed', endpoints: [] };
const tools: ExternalToolsStatusResponse = { probe: 'NotConfigured', servers: [] };

describe('SettingsStore', () => {
  let api: {
    getLlmEndpoints: ReturnType<typeof vi.fn>;
    getExternalTools: ReturnType<typeof vi.fn>;
  };
  let store: SettingsStore;

  beforeEach(() => {
    api = {
      getLlmEndpoints: vi.fn(() => of(llm)),
      getExternalTools: vi.fn(() => of(tools)),
    };
    TestBed.configureTestingModule({
      providers: [SettingsStore, { provide: SettingsApiService, useValue: api }],
    });
    store = TestBed.inject(SettingsStore);
  });

  it('starts idle with nothing loaded', () => {
    expect(store.llmLoadStatus()).toBe('idle');
    expect(store.externalToolsLoadStatus()).toBe('idle');
    expect(store.llmStatus()).toBeNull();
    expect(store.externalTools()).toBeNull();
  });

  it('loads both cards', async () => {
    await store.loadAll();

    expect(store.llmStatus()).toEqual(llm);
    expect(store.externalTools()).toEqual(tools);
    expect(store.llmLoadStatus()).toBe('loaded');
    expect(store.externalToolsLoadStatus()).toBe('loaded');
  });

  it('fails one card without touching the other', async () => {
    api.getExternalTools.mockReturnValue(throwError(() => new Error('down')));

    await store.loadAll();

    expect(store.externalToolsLoadStatus()).toBe('failed');
    expect(store.llmLoadStatus()).toBe('loaded');
  });

  it('retries only the external tools card', async () => {
    api.getExternalTools.mockReturnValueOnce(throwError(() => new Error('down')));
    await store.loadAll();
    api.getLlmEndpoints.mockClear();

    await store.loadExternalTools();

    expect(store.externalToolsLoadStatus()).toBe('loaded');
    expect(api.getLlmEndpoints).not.toHaveBeenCalled();
  });
});
