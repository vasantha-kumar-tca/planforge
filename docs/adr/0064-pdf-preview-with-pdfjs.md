# 0064. PDF preview renders with pdf.js (pdfjs-dist)

- **Status**: Accepted (approved at gate 1, 2026-12-15)
- **Date**: 2026-12-15
- **Extends**: [ADR 0063](0063-owner-checked-document-file-endpoint-and-word-preview-blocks.md)

## Context

The document preview ([plan](../plans/document-preview.md)) must show an uploaded PDF as
scrollable pages inside the app. The user wants to add "jump to the evidence page and highlight
the quote" later, so the renderer must let our code choose the page and find text. ADR 0063
serves the file as an `attachment` under a CSP `sandbox`, so the browser's own viewer cannot
open it.

## Decision

We add the npm package `pdfjs-dist` (Mozilla, Apache-2.0, 6.5.x, no runtime dependencies) to
`src/web` only. A dumb component `rm-pdf-pages` loads it with a dynamic `import()` so it is a
lazy chunk, fetches the bytes as an `ArrayBuffer` through the projects API service, and renders
each page to a `<canvas>` plus the pdf.js text layer, only when the page scrolls near view.

Safety settings are fixed in code: `isEvalSupported: false`, no annotation layer, no form or
script support, and the worker file (`pdf.worker.min.mjs`) is served from the app's own assets.

## Alternatives considered

- **Browser built-in viewer in an iframe or `<object>`**: no package, but our code cannot
  choose the page or highlight text reliably, it looks different per browser, it cannot be unit
  tested, and it needs the file served `inline` without a sandbox, which ADR 0063 forbids.
- **Render PDF pages to images on the server (PdfPig cannot rasterise; would need PDFium or
  similar)**: a native dependency, more server memory, and no selectable text.
- **`ngx-extended-pdf-viewer`**: a full viewer UI on top of pdf.js; much larger, its own
  toolbar and styles, and harder to fit the design system.

## Consequences

- Positive: one renderer on every browser, selectable text for screen readers and copy, and a
  clear path to page jumps and highlights (`page.getTextContent()`).
- Negative: a large lazy chunk (about 1 MB plus the worker) the first time a PDF is opened; the
  whole PDF is held in browser memory (uploads are capped at the ingestion size limit). If an
  app-wide CSP is added later it needs `worker-src 'self'`.
- Security: pdf.js has had a font-eval issue (CVE-2024-4367, fixed in 4.2.67); keeping
  `isEvalSupported: false` and updating the package with Dependabot covers that class.
- Enforcement: the `rm-pdf-pages` spec asserts the options passed to `getDocument`; review
  checks the package stays in `src/web` and is imported only by that component.
