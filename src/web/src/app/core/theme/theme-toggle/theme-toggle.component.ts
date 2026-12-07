import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Icon, type IconName } from '../../../shared/ui/icon/icon';
import { ThemeService } from '../theme.service';

/**
 * One button that cycles Light → Dark → System. The icon and the label say the current theme; the
 * accessible name says what pressing the button would do. In the rail it shows only the icon.
 */
@Component({
  selector: 'rm-theme-toggle',
  imports: [Icon],
  templateUrl: './theme-toggle.component.html',
  styleUrl: './theme-toggle.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ThemeToggleComponent {
  /** Hides the label, leaving the icon (the narrow rail and the top bar). */
  readonly compact = input(false);

  private readonly themes = inject(ThemeService);

  protected readonly theme = this.themes.current;
  protected readonly name = computed(() => {
    switch (this.theme()) {
      case 'light':
        return 'Light';
      case 'dark':
        return 'Dark';
      default:
        return 'System';
    }
  });
  protected readonly icon = computed<IconName>(() => {
    switch (this.theme()) {
      case 'light':
        return 'sun';
      case 'dark':
        return 'moon';
      default:
        return 'monitor';
    }
  });
  protected readonly label = computed(() => `Theme: ${this.name()}`);

  protected cycle(): void {
    this.themes.cycle();
  }
}
