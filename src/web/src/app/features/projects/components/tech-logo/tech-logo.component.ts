import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DomSanitizer, type SafeHtml } from '@angular/platform-browser';
import { logoFor } from './tech-logo';

/** A generic outline icon is drawn a little smaller than a brand mark so both look as big. */
const GENERIC_SIZE_RATIO = 0.86;

/**
 * The logo of a technology, or the generic icon of its container kind or delivery group. Decorative:
 * the name is always shown next to it. The markup is vendored in `tech-logos.ts` and `diagram-icons.ts`
 * (never user or model text), which is why it is marked as trusted: Angular's sanitiser would strip
 * the SVG.
 */
@Component({
  selector: 'rm-tech-logo',
  templateUrl: './tech-logo.component.html',
  styleUrl: './tech-logo.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TechLogoComponent {
  private readonly sanitizer = inject(DomSanitizer);

  readonly technology = input.required<string>();
  /** A container kind or a delivery group; its generic icon shows when the technology has no logo. */
  readonly fallback = input<string | null>(null);
  /** The width and height of a brand mark in pixels. */
  readonly size = input(40);

  protected readonly logo = computed(() => logoFor(this.technology(), this.fallback()));
  protected readonly markup = computed<SafeHtml>(() =>
    this.sanitizer.bypassSecurityTrustHtml(this.logo().svg),
  );
  protected readonly drawnSize = computed(() =>
    this.logo().isGeneric ? Math.round(this.size() * GENERIC_SIZE_RATIO) : this.size(),
  );
}
