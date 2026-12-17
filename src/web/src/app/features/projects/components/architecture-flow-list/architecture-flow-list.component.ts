import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { nextUniqueId } from '../../../../shared/ui/unique-id';
import { type ContextItem, type FlowLine } from './architecture-flow-list.model';

/**
 * The text twin of the architecture diagram, always visible: every arrow as a numbered step, then a
 * disclosure with the people and external systems and the passages that name them. It only displays
 * what it is given.
 */
@Component({
  selector: 'rm-architecture-flow-list',
  templateUrl: './architecture-flow-list.component.html',
  styleUrl: './architecture-flow-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ArchitectureFlowListComponent {
  readonly steps = input.required<readonly FlowLine[]>();
  readonly people = input.required<readonly ContextItem[]>();
  readonly externalSystems = input.required<readonly ContextItem[]>();

  protected readonly headingId = nextUniqueId('rm-flow-heading');
  protected readonly contextId = nextUniqueId('rm-flow-context');

  private readonly open = signal(false);
  protected readonly isOpen = this.open.asReadonly();

  protected readonly heading = computed(() => `Flow (${String(this.steps().length)} connections)`);
  protected readonly toggleText = computed(
    () =>
      `People and external systems (${String(this.people().length)} people, ` +
      `${String(this.externalSystems().length)} external systems)`,
  );
  protected readonly hasContext = computed(
    () => this.people().length + this.externalSystems().length > 0,
  );

  protected toggle(): void {
    this.open.update((open) => !open);
  }
}
