import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * The text an agent has written so far, marked as a draft. It is shown as plain text only, and it
 * is not a live region: the screen reader hears the step announcements, not every new line.
 */
@Component({
  selector: 'rm-agent-draft',
  templateUrl: './agent-draft.component.html',
  styleUrl: './agent-draft.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgentDraftComponent {
  readonly lines = input.required<readonly string[]>();

  protected readonly text = computed(() => this.lines().join('\n'));
  protected readonly hasText = computed(() => this.text().trim() !== '');
}
