import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  input,
  output,
  computed,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Button } from '../button/button';
import { IconButton } from '../icon-button/icon-button';
import { Icon, type IconName } from '../icon/icon';
import { nextUniqueId } from '../unique-id';

/** One entry of the menu. `id` is what `selected` emits. */
export interface OverflowMenuItem {
  readonly id: string;
  readonly label: string;
}

type FirstFocus = 'first' | 'last';

/**
 * A "more actions" menu behind a three-dot icon button. The actions are items, each named in text.
 *
 * Keyboard (WAI-ARIA menu button): Enter, Space or ArrowDown on the trigger opens the menu on the
 * first item, ArrowUp on the last. Inside, ArrowDown and ArrowUp move (and wrap), Home and End
 * jump, Enter or Space picks. Escape and Tab close it and focus returns to the trigger. A click
 * outside closes it.
 *
 * With `triggerText` the trigger is a labelled quiet compact button (icon, text, chevron) instead
 * of the three-dot icon. There `disabled` and `busy` use `aria-disabled`, so the trigger stays
 * focusable, and neither opens the menu.
 */
@Component({
  selector: 'rm-overflow-menu',
  imports: [Button, IconButton, Icon],
  templateUrl: './overflow-menu.html',
  styleUrl: './overflow-menu.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'closeOnOutsideClick($event)' },
})
export class OverflowMenu {
  /** Names the trigger, for example "More actions for Atlas". */
  readonly label = input.required<string>();
  readonly items = input.required<readonly OverflowMenuItem[]>();
  /** The trigger is disabled, for example while the owner applies a decision. */
  readonly disabled = input(false);
  /** False takes the trigger out of the Tab order, for a grid that moves focus with arrow keys. */
  readonly tabbable = input(true);
  /** Visible text of a labelled trigger, for example "Export deck". Empty keeps the icon-only form. */
  readonly triggerText = input('');
  /** Icon before the text of a labelled trigger. */
  readonly triggerIcon = input<IconName | null>(null);
  /** A labelled trigger shows `busyText` and ignores the menu while an action runs. */
  readonly busy = input(false);
  readonly busyText = input<string | null>(null);
  /** Id of the element that explains why a labelled trigger is disabled. */
  readonly describedBy = input<string | null>(null);
  readonly selected = output<string>();

  protected readonly menuId = nextUniqueId('rm-overflow-menu');
  protected readonly isOpen = signal(false);
  protected readonly labelled = computed(() => this.triggerText() !== '');
  private readonly inactive = computed(() => this.disabled() || (this.labelled() && this.busy()));

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly trigger = viewChild.required<string, ElementRef<HTMLButtonElement>>('trigger', {
    read: ElementRef,
  });
  private readonly menuItems = viewChildren<ElementRef<HTMLButtonElement>>('menuItem');

  protected toggle(): void {
    if (this.inactive()) {
      return;
    }
    if (this.isOpen()) {
      this.close();
    } else {
      this.open('first');
    }
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.open('first');
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.open('last');
    }
  }

  protected onMenuKeydown(event: KeyboardEvent): void {
    switch (event.key) {
      case 'ArrowDown':
        this.moveFocus(event, 1);
        break;
      case 'ArrowUp':
        this.moveFocus(event, -1);
        break;
      case 'Home':
        this.focusItem(event, 0);
        break;
      case 'End':
        this.focusItem(event, this.menuItems().length - 1);
        break;
      case 'Escape':
        event.preventDefault();
        this.closeAndFocusTrigger();
        break;
      case 'Tab':
        // No preventDefault: focus goes back to the trigger first, so Tab moves on from there.
        this.closeAndFocusTrigger();
        break;
    }
  }

  protected pick(id: string): void {
    if (!this.inactive()) {
      this.selected.emit(id);
    }
    this.closeAndFocusTrigger();
  }

  protected closeOnOutsideClick(event: Event): void {
    const target = event.target;
    if (this.isOpen() && target instanceof Node && !this.host.nativeElement.contains(target)) {
      this.close();
    }
  }

  private open(first: FirstFocus): void {
    if (this.inactive()) {
      return;
    }
    this.isOpen.set(true);
    afterNextRender(
      () => {
        const items = this.menuItems();
        items.at(first === 'first' ? 0 : -1)?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  private close(): void {
    this.isOpen.set(false);
  }

  private closeAndFocusTrigger(): void {
    this.close();
    this.trigger().nativeElement.focus();
  }

  private moveFocus(event: KeyboardEvent, step: number): void {
    const items = this.menuItems();
    const current = items.findIndex((item) => item.nativeElement === document.activeElement);
    this.focusItem(event, (current + step + items.length) % items.length);
  }

  private focusItem(event: KeyboardEvent, index: number): void {
    event.preventDefault();
    this.menuItems()[index]?.nativeElement.focus();
  }
}
