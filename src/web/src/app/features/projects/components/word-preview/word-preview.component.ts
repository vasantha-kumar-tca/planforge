import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import {
  PREVIEW_NO_TEXT_MESSAGE,
  PREVIEW_TRUNCATED_NOTE,
  WORD_PREVIEW_NOTE,
} from '../../data-access/document-preview-messages';
import { type WordBlock } from '../../models/document-preview.model';
import { wordViewOf } from './word-preview-view';

/**
 * A Word document as headings, paragraphs, lists and tables. Every text is bound as text, never
 * as HTML. Lists are drawn by the recursive template below, one nesting level per `ul`/`ol`.
 */
@Component({
  selector: 'rm-word-preview',
  imports: [NgTemplateOutlet],
  templateUrl: './word-preview.component.html',
  styleUrl: './word-preview.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WordPreviewComponent {
  readonly blocks = input.required<readonly WordBlock[]>();
  readonly isTruncated = input(false);

  protected readonly views = computed(() => wordViewOf(this.blocks()));
  protected readonly note = WORD_PREVIEW_NOTE;
  protected readonly truncatedNote = PREVIEW_TRUNCATED_NOTE;
  protected readonly noTextMessage = PREVIEW_NO_TEXT_MESSAGE;
}
