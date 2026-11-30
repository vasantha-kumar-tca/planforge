import { type RequirementsDocument } from './document.model';

export interface ProjectRequest {
  readonly name: string;
  readonly durationWeeks: number;
}

/**
 * What the form sends: the same as {@link ProjectRequest}, except an empty duration is `null`
 * (the API reports it as missing, so the person sees the API's message).
 */
export interface ProjectDraft {
  readonly name: string;
  readonly durationWeeks: number | null;
}

export interface ProjectSummary {
  readonly id: string;
  readonly name: string;
  readonly durationWeeks: number;
  readonly documentCount: number;
  readonly createdAt: string;
  readonly updatedAt: string;
}

export interface ProjectDetail extends Omit<ProjectSummary, 'documentCount'> {
  readonly documents: readonly RequirementsDocument[];
}

/** The limits the UI shows and pre-checks; the API enforces them too. */
export interface ProjectRules {
  readonly maxNameLength: number;
  readonly minDurationWeeks: number;
  readonly maxDurationWeeks: number;
  readonly maxFileBytes: number;
  readonly acceptedFileExtensions: readonly string[];
  readonly maxChunksPerDocument: number;
}
