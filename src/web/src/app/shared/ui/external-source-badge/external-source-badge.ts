import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Marks a link or fact that came from an external source such as Microsoft Learn, so people can
 * tell it from the model's own knowledge. Hidden from assistive technology: the link it belongs to
 * says "external source" once. The source name comes from the API, never a literal.
 */
@Component({
  selector: 'rm-external-source-badge',
  host: { 'aria-hidden': 'true' },
  template: 'External · {{ source() }}',
  styleUrl: './external-source-badge.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExternalSourceBadge {
  /** The source's name for people, for example "Microsoft Learn". */
  readonly source = input.required<string>();
}
