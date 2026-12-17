import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Disclosure } from '../../../../shared/ui/disclosure/disclosure';
import { Icon } from '../../../../shared/ui/icon/icon';
import {
  type ExternalReference,
  type ExternalToolUsage,
  type TechChoice,
} from '../../models/planning.model';
import { SourceLinksComponent } from '../source-links/source-links.component';

/**
 * What an agent did with external tools in a step: per source, how many calls were made, refused
 * or failed, and the pages it cited. The counts come from the server, never from model text.
 * Nothing is drawn when no usage was recorded.
 */
@Component({
  selector: 'rm-external-tools-summary',
  imports: [Disclosure, Icon, SourceLinksComponent],
  templateUrl: './external-tools-summary.component.html',
  styleUrl: './external-tools-summary.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExternalToolsSummaryComponent {
  readonly usage = input.required<ExternalToolUsage | null>();
  readonly citedPages = input.required<readonly ExternalReference[]>();
  /** The blueprint choices; with them the summary says across how many choices pages were cited. */
  readonly choices = input<readonly TechChoice[]>([]);
  /** The one-line summary shown while collapsed; a source problem stays visible there. */
  protected readonly summaryText = computed(() => {
    const count = this.citedPages().length;
    const cited =
      count === 0 ? 'no pages cited' : `${String(count)} ${count === 1 ? 'page' : 'pages'} cited`;
    const unavailable = this.usage()?.sources.some((source) => source.unavailable) ?? false;
    return unavailable ? `${cited} · source unavailable` : cited;
  });
  protected readonly choiceCoverage = computed(() => {
    const choices = this.choices();
    return choices.length === 0
      ? null
      : {
          cited: choices.filter((choice) => choice.references.length > 0).length,
          total: choices.length,
        };
  });
}
