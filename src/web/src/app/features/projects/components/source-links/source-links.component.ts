import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ExternalSourceBadge } from '../../../../shared/ui/external-source-badge/external-source-badge';
import { type ExternalReference } from '../../models/planning.model';

/**
 * The documentation pages an agent cited, as links that open in a new tab. Each page is one a tool
 * returned in the same agent step (ADR 0015); the component only displays them, each with a badge that
 * says it came from an external source.
 */
@Component({
  selector: 'rm-source-links',
  imports: [ExternalSourceBadge],
  templateUrl: './source-links.component.html',
  styleUrl: './source-links.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SourceLinksComponent {
  readonly references = input.required<readonly ExternalReference[]>();
}
