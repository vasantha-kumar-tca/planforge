import { type DocumentProgressEvent, type RequirementsDocument } from '../models/document.model';
import {
  type ProjectDetail,
  type ProjectRules,
  type ProjectSummary,
} from '../models/project.model';

export const PROJECT_ID = '11111111-1111-1111-1111-111111111111';

export const rules: ProjectRules = {
  maxNameLength: 120,
  minDurationWeeks: 1,
  maxDurationWeeks: 520,
  maxFileBytes: 104_857_600,
  acceptedFileExtensions: ['.txt', '.md', '.markdown'],
  maxChunksPerDocument: 500,
};

export function summary(overrides: Partial<ProjectSummary> = {}): ProjectSummary {
  return {
    id: PROJECT_ID,
    name: 'Payments revamp',
    durationWeeks: 12,
    documentCount: 0,
    createdAt: '2026-01-01T09:00:00Z',
    updatedAt: '2026-01-02T09:00:00Z',
    ...overrides,
  };
}

export function document(overrides: Partial<RequirementsDocument> = {}): RequirementsDocument {
  return {
    id: 'doc-1',
    projectId: PROJECT_ID,
    fileName: 'scope.md',
    source: 'Uploaded',
    format: 'Markdown',
    sizeBytes: 2048,
    status: 'Ready',
    processingAttempts: 1,
    chunkCount: 12,
    failure: null,
    createdAt: '2026-01-01T09:00:00Z',
    updatedAt: '2026-01-01T09:01:00Z',
    ...overrides,
  };
}

export function detail(
  documents: readonly RequirementsDocument[] = [],
  overrides: Partial<Omit<ProjectDetail, 'documents'>> = {},
): ProjectDetail {
  const { id, name, durationWeeks, createdAt, updatedAt } = summary();
  return { id, name, durationWeeks, createdAt, updatedAt, ...overrides, documents };
}

export function progress(overrides: Partial<DocumentProgressEvent> = {}): DocumentProgressEvent {
  return {
    documentId: 'doc-1',
    status: 'Checking',
    percent: null,
    chunkCount: null,
    failure: null,
    ...overrides,
  };
}
