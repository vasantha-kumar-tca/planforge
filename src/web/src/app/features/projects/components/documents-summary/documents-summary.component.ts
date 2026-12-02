import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatCount } from '../../../../shared/format/format-count';
import { type SummaryItem, SummaryItems } from '../../../../shared/ui/summary-items/summary-items';
import { type DocumentRow } from '../../data-access/document-row';

/**
 * The summary line of the Documents tab: how many documents, how many are ready, and, when there
 * are any, how many are still processing and how many failed. It counts the rows and nothing else.
 */
@Component({
  selector: 'rm-documents-summary',
  imports: [SummaryItems],
  template: '<rm-summary-items [items]="items()" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentsSummaryComponent {
  readonly rows = input.required<readonly DocumentRow[]>();

  protected readonly items = computed<readonly SummaryItem[]>(() => {
    const rows = this.rows();
    const ready = rows.filter((row) => row.stage === 'ready').length;
    const failed = rows.filter((row) => row.stage === 'failed').length;
    const processing = rows.length - ready - failed;
    const items: SummaryItem[] = [
      { key: 'total', text: formatCount(rows.length, 'document', 'documents'), icon: null },
      { key: 'ready', text: `${String(ready)} ready`, icon: 'done' },
    ];
    if (processing > 0) {
      items.push({ key: 'processing', text: `${String(processing)} processing`, icon: null });
    }
    if (failed > 0) {
      items.push({ key: 'failed', text: `${String(failed)} failed`, icon: 'warning' });
    }
    return items;
  });
}
