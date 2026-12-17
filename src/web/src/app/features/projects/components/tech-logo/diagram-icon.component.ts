import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DomSanitizer, type SafeHtml } from '@angular/platform-browser';
import { iconMarkupOf } from './diagram-icons';

/**
 * A small icon of the architecture diagram: an origin, the person, the gap warning, or the generic
 * icon of a kind. Decorative: the words next to it carry the meaning. The markup is vendored in
 * `diagram-icons.ts` (never user or model text), so it is marked as trusted; the sanitiser would strip the SVG.
 * It takes the colour of the text around it.
 */
@Component({
  selector: 'rm-diagram-icon',
  template: `<svg
    aria-hidden="true"
    focusable="false"
    viewBox="0 0 24 24"
    [class.is-filled]="isFilled()"
    [attr.width]="size()"
    [attr.height]="size()"
  >
    <g [innerHTML]="markup()"></g>
  </svg>`,
  styleUrl: './diagram-icon.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DiagramIconComponent {
  private readonly sanitizer = inject(DomSanitizer);

  readonly name = input.required<string>();
  readonly size = input(16);

  protected readonly isFilled = computed(() => this.name() === 'Person');
  protected readonly markup = computed<SafeHtml>(() =>
    this.sanitizer.bypassSecurityTrustHtml(iconMarkupOf(this.name())),
  );
}
