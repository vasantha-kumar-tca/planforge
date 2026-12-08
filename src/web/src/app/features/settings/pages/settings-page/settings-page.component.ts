import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  type OnInit,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { ExternalToolsCardComponent } from '../../components/external-tools-card/external-tools-card.component';
import { LlmEndpointsCardComponent } from '../../components/llm-endpoints-card/llm-endpoints-card.component';
import { SettingsStore } from '../../data-access/settings.store';
import { ViewLayout } from '../../../../shared/ui/view-layout/view-layout';

/**
 * The Settings screen: a read-only status of the language model endpoints and the external tools.
 * Each card loads and fails on its own; the page retries one card at a time and announces the
 * outcome in a polite status region.
 */
@Component({
  selector: 'rm-settings-page',
  imports: [ExternalToolsCardComponent, LlmEndpointsCardComponent, ViewLayout],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent implements OnInit {
  protected readonly store = inject(SettingsStore);
  protected readonly announcement = signal('');

  protected readonly isLlmLoading = computed(() => isLoading(this.store.llmLoadStatus()));
  protected readonly isExternalToolsLoading = computed(() =>
    isLoading(this.store.externalToolsLoadStatus()),
  );

  private readonly injector = inject(Injector);
  private readonly externalToolsCard = viewChild(ExternalToolsCardComponent, { read: ElementRef });
  private readonly llmCard = viewChild(LlmEndpointsCardComponent, { read: ElementRef });

  ngOnInit(): void {
    void this.store.loadAll();
  }

  protected async retryLlm(): Promise<void> {
    await this.store.loadLlm();
    this.announcement.set(
      this.store.llmLoadStatus() === 'loaded'
        ? 'Language model endpoints loaded'
        : 'Could not load the language model status.',
    );
    this.focusCard(this.llmCard());
  }

  protected async retryExternalTools(): Promise<void> {
    await this.store.loadExternalTools();
    this.announcement.set(
      this.store.externalToolsLoadStatus() === 'loaded'
        ? 'External tools loaded'
        : 'Could not load the external tools status.',
    );
    this.focusCard(this.externalToolsCard());
  }

  /** The Try again button leaves with the error panel, so focus moves to the card's heading. */
  private focusCard(card: ElementRef<HTMLElement> | undefined): void {
    afterNextRender(
      () => {
        card?.nativeElement.querySelector<HTMLElement>('h2')?.focus();
      },
      { injector: this.injector },
    );
  }
}

function isLoading(status: string): boolean {
  return status === 'idle' || status === 'loading';
}
