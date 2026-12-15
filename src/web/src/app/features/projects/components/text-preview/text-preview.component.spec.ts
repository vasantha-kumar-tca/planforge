import { type ComponentFixture, TestBed } from '@angular/core/testing';
import {
  PREVIEW_NO_TEXT_MESSAGE,
  PREVIEW_TRUNCATED_NOTE,
} from '../../data-access/document-preview-messages';
import { TextPreviewComponent } from './text-preview.component';

describe('TextPreviewComponent', () => {
  let fixture: ComponentFixture<TextPreviewComponent>;

  async function show(text: string, isTruncated = false): Promise<HTMLElement> {
    fixture = TestBed.createComponent(TextPreviewComponent);
    fixture.componentRef.setInput('text', text);
    fixture.componentRef.setInput('isTruncated', isTruncated);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the text as written in a labelled region', async () => {
    const host = await show('# Title\n- item');

    const region = host.querySelector('[aria-label="Document text"]');
    expect(region?.textContent).toBe('# Title\n- item');
  });

  it('shows markup as text and never creates elements from it', async () => {
    const host = await show('<script>alert(1)</script><b>bold</b>');

    expect(host.querySelector('script')).toBeNull();
    expect(host.querySelector('b')).toBeNull();
    expect(host.textContent).toContain('<script>alert(1)</script>');
  });

  it('says it is plain text', async () => {
    const host = await show('hello');

    expect(host.textContent).toContain('Shown as plain text.');
  });

  it('notes that only the first part is shown when truncated', async () => {
    const host = await show('hello', true);

    expect(host.textContent).toContain(PREVIEW_TRUNCATED_NOTE);
  });

  it('does not show the truncation note for a whole document', async () => {
    const host = await show('hello');

    expect(host.textContent).not.toContain(PREVIEW_TRUNCATED_NOTE);
  });

  it('says there is no text instead of an empty region', async () => {
    const host = await show('');

    expect(host.textContent).toContain(PREVIEW_NO_TEXT_MESSAGE);
    expect(host.querySelector('[aria-label="Document text"]')).toBeNull();
  });
});
