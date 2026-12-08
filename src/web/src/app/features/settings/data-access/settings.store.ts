import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type ExternalToolsStatusResponse } from '../models/external-tools.model';
import { type LlmEndpointStatusResponse } from '../models/llm-endpoints.model';
import { SettingsApiService } from './settings-api.service';

export type LoadStatus = 'idle' | 'loading' | 'loaded' | 'failed';

/**
 * The Settings screen's state: two read-only cards that load and fail independently. Provided by
 * the feature route, so it lives and dies with the screen.
 */
@Injectable()
export class SettingsStore {
  private readonly api = inject(SettingsApiService);

  private readonly llm = signal<LlmEndpointStatusResponse | null>(null);
  private readonly llmLoad = signal<LoadStatus>('idle');
  private readonly tools = signal<ExternalToolsStatusResponse | null>(null);
  private readonly toolsLoad = signal<LoadStatus>('idle');

  readonly llmStatus = this.llm.asReadonly();
  readonly llmLoadStatus = this.llmLoad.asReadonly();
  readonly externalTools = this.tools.asReadonly();
  readonly externalToolsLoadStatus = this.toolsLoad.asReadonly();

  async loadAll(): Promise<void> {
    await Promise.all([this.loadLlm(), this.loadExternalTools()]);
  }

  async loadLlm(): Promise<void> {
    this.llmLoad.set('loading');
    try {
      this.llm.set(await firstValueFrom(this.api.getLlmEndpoints()));
      this.llmLoad.set('loaded');
    } catch {
      this.llmLoad.set('failed');
    }
  }

  async loadExternalTools(): Promise<void> {
    this.toolsLoad.set('loading');
    try {
      this.tools.set(await firstValueFrom(this.api.getExternalTools()));
      this.toolsLoad.set('loaded');
    } catch {
      this.toolsLoad.set('failed');
    }
  }
}
