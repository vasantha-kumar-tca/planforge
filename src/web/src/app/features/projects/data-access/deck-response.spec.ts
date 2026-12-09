import { HttpHeaders, HttpResponse } from '@angular/common/http';
import { DEFAULT_DECK_FILE_NAME, deckFrom, fileNameFrom } from './deck-response';

function response(headers: Record<string, string>): HttpResponse<Blob> {
  return new HttpResponse({ body: new Blob(['x']), headers: new HttpHeaders(headers) });
}

describe('fileNameFrom', () => {
  it('prefers the encoded name and decodes it', () => {
    expect(
      fileNameFrom("attachment; filename=plain.pptx; filename*=UTF-8''caf%C3%A9-v3.pptx"),
    ).toBe('café-v3.pptx');
  });

  it('reads a plain quoted name', () => {
    expect(fileNameFrom('attachment; filename="harbourview-v3.pptx"')).toBe('harbourview-v3.pptx');
  });

  it('reads a plain unquoted name', () => {
    expect(fileNameFrom('attachment; filename=harbourview-v3.pptx')).toBe('harbourview-v3.pptx');
  });

  it('falls back to the plain name when the encoded one is malformed', () => {
    expect(fileNameFrom("attachment; filename=a.pptx; filename*=UTF-8''%E0%A4%A")).toBe('a.pptx');
  });

  it('answers null without a header or a name', () => {
    expect(fileNameFrom(null)).toBeNull();
    expect(fileNameFrom('attachment')).toBeNull();
  });
});

describe('deckFrom', () => {
  it('takes the file name and the agent narrative from the headers', () => {
    const deck = deckFrom(
      response({
        'Content-Disposition': 'attachment; filename="a-v1-executive.pptx"',
        'ReqMapper-Deck-Narrative': 'Agent',
      }),
    );

    expect(deck.fileName).toBe('a-v1-executive.pptx');
    expect(deck.narrative).toBe('Agent');
    expect(deck.blob.size).toBe(1);
  });

  it('reports the fallback narrative', () => {
    expect(deckFrom(response({ 'ReqMapper-Deck-Narrative': 'Fallback' })).narrative).toBe(
      'Fallback',
    );
  });

  it('uses the default name and the agent narrative when the headers are missing', () => {
    const deck = deckFrom(response({}));

    expect(deck.fileName).toBe(DEFAULT_DECK_FILE_NAME);
    expect(deck.narrative).toBe('Agent');
  });
});
