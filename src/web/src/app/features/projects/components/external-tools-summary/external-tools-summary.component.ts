import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../../../../shared/ui/icon/icon';
import { type ExternalReference, type ExternalToolUsage } from '../../models/planning.model';
import { SourceLinksComponent } from '../source-links/source-links.component';

/**
 * What an agent did with external tools in a step: per source, how many calls were made, refused
 * or failed, and the pages it cited. The counts come from the server, never from model text.
 * Nothing is drawn when no usage was recorded.
 */
@Component({
  selector: 'rm-external-tools-summary',
  imports: [Icon, SourceLinksComponent],
  templateUrl: './external-tools-summary.component.html',
  styleUrl: './external-tools-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExternalToolsSummaryComponent {
  readonly usage = input.required<ExternalToolUsage | null>();
  readonly citedPages = input.required<readonly ExternalReference[]>();
}
