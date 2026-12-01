# 0031. Use the XHR HTTP backend for upload progress

- **Status**: Accepted
- **Date**: 2026-12-01

## Context

Every document upload, pasted text and files alike, failed at once with "The upload stopped
because the connection was lost...". No request reached nginx or the API.

The cause is in the browser, not the server:

- On Angular 22, a plain `provideHttpClient()` uses the **fetch** backend (`FetchBackend`).
- [`ProjectsApiService.uploadDocument()`](../../src/web/src/app/features/projects/data-access/projects-api.service.ts)
  posts with `observe: 'events'` and `reportUploadProgress: true`, because the
  [Projects UX spec](../ux/projects.md) shows a percentage while uploading, taken from the
  browser's upload progress.
- To report upload progress, the fetch backend sends the body as a `ReadableStream`
  (`duplex: 'half'`).
- Chrome allows streamed request bodies only over HTTP/2 or QUIC. The Docker stack (nginx on
  :8080, [ADR 0027](0027-run-the-whole-app-from-docker-compose-for-demos.md)) and the Angular dev
  server on :4200 speak HTTP/1.1. Chrome rejects the request before sending it
  (`net::ERR_ALPN_NEGOTIATION_FAILED`, also seen as `ERR_H2_OR_QUIC_REQUIRED`).
- Angular reports that as an `HttpErrorResponse` with status 0, which the app shows as
  "connection lost". A plain string POST to the same URL, without progress, returns 202.

`XMLHttpRequest` reports upload progress through `xhr.upload.onprogress` with an ordinary body,
so it works over HTTP/1.1.

## Decision

We register the HTTP client with the XHR backend: `provideHttpClient(withXhr())` in
[`app.config.ts`](../../src/web/src/app/app.config.ts). Every `HttpClient` request in the app
uses `XMLHttpRequest`.

## Alternatives considered

- **Serve HTTP/2.** Browsers only speak HTTP/2 over TLS, so this means certificates for nginx,
  for the :4200 dev server and for every developer machine. That is a lot of setup to keep one
  progress bar, and it makes the demo stack harder to run.
- **Drop upload progress.** Posting without `reportUploadProgress` works over fetch, but it
  removes the upload percentage the UX spec requires, and large files would show no feedback.
- **Choose the backend per request.** Use XHR only for uploads and fetch elsewhere. Angular has no
  simple per-request option for this; it would need a custom `HttpBackend` that routes requests,
  which is more code for no current benefit.

## Consequences

- Positive: uploads work over HTTP/1.1 in Docker and in development, with progress.
- Negative: we lose fetch-only features: streamed response bodies, `keepalive` and fetch
  `priority`. The app uses none of them today. No `HttpClient` call sets `keepalive`, `priority`
  or `reportDownloadProgress`, and live document progress uses `EventSource` (server-sent events),
  not `HttpClient`
  ([`document-events.service.ts`](../../src/web/src/app/features/projects/data-access/document-events.service.ts)).
  A future feature that needs one of these has to revisit this ADR.
- Revisit when the stack moves to HTTP/2 with TLS, or when Angular's fetch backend can report
  upload progress without streaming the request body.
- Out of scope: status 0 is shown as "connection lost", which misled this diagnosis. Changing
  that wording is a separate backlog item.
- Enforcement: [`app.config.spec.ts`](../../src/web/src/app/app.config.spec.ts) asserts that the
  resolved `HttpBackend` is `HttpXhrBackend`, so switching back to fetch fails the frontend tests.
