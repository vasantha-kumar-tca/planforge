import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';

/**
 * The text an agent has written so far, marked as a draft. It is a collapsed disclosure: only the
 * summary shows until the user opens it, and the opened text has a fixed height and scrolls inside
 * itself, so streaming never pushes the page down. It is not a live region: the screen reader hears
 * the step announcements, not every new line.
 */
@Component({
  selector: 'rm-agent-draft',
  imports: [Icon],
  templateUrl: './agent-draft.component.html',
  styleUrl: './agent-draft.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgentDraftComponent {
  readonly lines = input.required<readonly string[]>();
  /** The agent's name, when the draft should say whose it is. */
  readonly label = input('Draft');

  protected readonly text = computed(() => this.lines().join('\n'));
  protected readonly hasText = computed(() => this.text().trim() !== '');
}
