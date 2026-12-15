import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button } from '../button/button';

/**
 * Picks files by dragging them onto the zone or through a "Choose files" button. It reports
 * the chosen files and nothing else: type and size rules belong to the owner. Messages the
 * owner passes in are shown in an alert list that the button is described by. The list is in the
 * page only while there is a message, so a page without an error has no alert (audit C11).
 */
@Component({
  selector: 'rm-file-drop-zone',
  imports: [Button],
  templateUrl: './file-drop-zone.html',
  styleUrl: './file-drop-zone.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FileDropZone {
  /** The picker's `accept` value, for example ".txt,.md". */
  readonly accept = input('');
  readonly multiple = input(true);
  readonly buttonLabel = input('Choose files');
  readonly hint = input<string | null>(null);
  /** The id of text the owner shows outside the zone (for example a hint above it) that describes the button. */
  readonly describedBy = input<string | null>(null);
  readonly disabled = input(false);
  /** Error lines to show; the owner clears them when it wants. */
  readonly messages = input<readonly string[]>([]);
  /** An id prefix so the hint and messages can be referenced. */
  readonly zoneId = input.required<string>();

  readonly filesSelected = output<File[]>();

  protected readonly dragging = signal(false);

  protected readonly buttonDescription = computed(() => {
    const ids = [
      this.describedBy(),
      this.messages().length > 0 ? this.zoneId() + '-messages' : null,
    ];
    const present = ids.filter((id) => id !== null);
    return present.length > 0 ? present.join(' ') : null;
  });

  private readonly picker = viewChild.required<ElementRef<HTMLInputElement>>('picker');
  private readonly choose = viewChild.required<string, ElementRef<HTMLButtonElement>>('choose', {
    read: ElementRef,
  });

  protected openPicker(): void {
    this.picker().nativeElement.click();
  }

  protected onPicked(): void {
    const element = this.picker().nativeElement;
    this.emit(element.files);
    element.value = '';
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.disabled()) {
      this.dragging.set(true);
    }
  }

  /** Moving over a child of the zone also fires `dragleave`; only leaving the zone ends the drag. */
  protected onDragLeave(event: DragEvent): void {
    const zone = event.currentTarget;
    const entered = event.relatedTarget;
    if (zone instanceof Node && entered instanceof Node && zone.contains(entered)) {
      return;
    }
    this.dragging.set(false);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    if (!this.disabled()) {
      this.emit(event.dataTransfer?.files ?? null);
    }
  }

  /** Moves keyboard focus to the Choose files button. */
  focus(): void {
    this.choose().nativeElement.focus();
  }

  private emit(files: FileList | null): void {
    if (files !== null && files.length > 0) {
      this.filesSelected.emit(Array.from(files));
    }
  }
}
