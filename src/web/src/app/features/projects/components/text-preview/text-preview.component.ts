import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import {
  PREVIEW_NO_TEXT_MESSAGE,
  PREVIEW_TRUNCATED_NOTE,
} from '../../data-access/document-preview-messages';

/**
 * A text, Markdown or pasted document as plain text. The text is bound as text, never as HTML,
 * so markup and Markdown in a file stay visible as written.
 */
@Component({
  selector: 'rm-text-preview',
  templateUrl: './text-preview.component.html',
  styleUrl: './text-preview.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextPreviewComponent {
  readonly text = input.required<string>();
  readonly isTruncated = input(false);

  protected readonly truncatedNote = PREVIEW_TRUNCATED_NOTE;
  protected readonly noTextMessage = PREVIEW_NO_TEXT_MESSAGE;
}
