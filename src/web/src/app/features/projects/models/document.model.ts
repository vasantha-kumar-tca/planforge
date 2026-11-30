/** Where a document is in processing. Mirrors the API's `DocumentStatus` (plan section 3.7). */
export type DocumentStatus = 'Queued' | 'Checking' | 'Extracting' | 'Chunking' | 'Ready' | 'Failed';

/** Why a document failed: a stable code and the message to show as is. */
export interface DocumentFailure {
  readonly code: string;
  readonly message: string;
}

export interface RequirementsDocument {
  readonly id: string;
  readonly projectId: string;
  readonly fileName: string;
  readonly source: 'Pasted' | 'Uploaded';
  readonly format: 'PlainText' | 'Markdown' | 'Pdf' | 'Docx' | 'Pptx' | null;
  readonly sizeBytes: number;
  readonly status: DocumentStatus;
  readonly processingAttempts: number;
  readonly chunkCount: number | null;
  readonly failure: DocumentFailure | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

/** One `progress` server-sent event. `percent` is only set while Extracting. */
export interface DocumentProgressEvent {
  readonly documentId: string;
  readonly status: DocumentStatus;
  readonly percent: number | null;
  readonly chunkCount: number | null;
  readonly failure: DocumentFailure | null;
}
