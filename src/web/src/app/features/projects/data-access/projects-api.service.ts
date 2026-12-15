import {
  HttpClient,
  type HttpResponse,
  HttpEventType,
  HttpHeaders,
  type HttpEvent,
  HttpParams,
} from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, filter, map } from 'rxjs';
import { type DocumentPreview } from '../models/document-preview.model';
import { type RequirementsDocument } from '../models/document.model';
import {
  type ProjectDetail,
  type ProjectDraft,
  type ProjectRules,
  type ProjectSummary,
} from '../models/project.model';
import { type UploadSource } from './document-row';

const PROJECTS_URL = '/api/projects';
const RAW_BYTES = 'application/octet-stream';
const PLAIN_TEXT = 'text/plain';

/** What an upload reports: how far the bytes are, then the stored document. */
export type UploadEvent =
  | { readonly kind: 'progress'; readonly percent: number }
  | { readonly kind: 'accepted'; readonly document: RequirementsDocument };

/** The Projects HTTP calls (plan section 3.2). No state and no error handling: the stores do that. */
@Injectable({ providedIn: 'root' })
export class ProjectsApiService {
  private readonly http = inject(HttpClient);

  listProjects(): Observable<ProjectSummary[]> {
    return this.http.get<ProjectSummary[]>(PROJECTS_URL);
  }

  getRules(): Observable<ProjectRules> {
    return this.http.get<ProjectRules>(`${PROJECTS_URL}/rules`);
  }

  createProject(draft: ProjectDraft): Observable<ProjectDetail> {
    return this.http.post<ProjectDetail>(PROJECTS_URL, draft);
  }

  getProject(id: string): Observable<ProjectDetail> {
    return this.http.get<ProjectDetail>(`${PROJECTS_URL}/${id}`);
  }

  updateProject(id: string, draft: ProjectDraft): Observable<ProjectDetail> {
    return this.http.put<ProjectDetail>(`${PROJECTS_URL}/${id}`, draft);
  }

  deleteProject(id: string): Observable<null> {
    return this.http.delete<null>(`${PROJECTS_URL}/${id}`);
  }

  getDocument(projectId: string, documentId: string): Observable<RequirementsDocument> {
    return this.http.get<RequirementsDocument>(
      `${PROJECTS_URL}/${projectId}/documents/${documentId}`,
    );
  }

  /** What the dialog shows: a kind, and for Word and text the content. 404 and 422 carry a problem `code`. */
  getDocumentPreview(projectId: string, documentId: string): Observable<DocumentPreview> {
    return this.http.get<DocumentPreview>(
      `${PROJECTS_URL}/${projectId}/documents/${documentId}/preview`,
    );
  }

  /** The original file as a Blob; the response carries the file name in `Content-Disposition`. */
  getDocumentFile(projectId: string, documentId: string): Observable<HttpResponse<Blob>> {
    return this.http.get(`${PROJECTS_URL}/${projectId}/documents/${documentId}/file`, {
      observe: 'response',
      responseType: 'blob',
    });
  }

  deleteDocument(projectId: string, documentId: string): Observable<null> {
    return this.http.delete<null>(`${PROJECTS_URL}/${projectId}/documents/${documentId}`);
  }

  /**
   * Sends a file as raw bytes, or pasted text as `text/plain` with no `fileName`. Unsubscribing
   * aborts the request, which is how Cancel upload stops it.
   */
  uploadDocument(projectId: string, source: UploadSource): Observable<UploadEvent> {
    const url = `${PROJECTS_URL}/${projectId}/documents`;
    const request =
      source.kind === 'file'
        ? this.http.post<RequirementsDocument>(url, source.file, {
            params: new HttpParams().set('fileName', source.file.name),
            headers: new HttpHeaders({ 'Content-Type': RAW_BYTES }),
            observe: 'events',
            reportUploadProgress: true,
          })
        : this.http.post<RequirementsDocument>(url, source.text, {
            headers: new HttpHeaders({ 'Content-Type': PLAIN_TEXT }),
            observe: 'events',
            reportUploadProgress: true,
          });
    return request.pipe(
      map(toUploadEvent),
      filter((event) => event !== null),
    );
  }
}

function toUploadEvent(event: HttpEvent<RequirementsDocument>): UploadEvent | null {
  if (event.type === HttpEventType.UploadProgress) {
    const percent =
      event.total === undefined || event.total === 0 ? 0 : (event.loaded / event.total) * 100;
    return { kind: 'progress', percent: Math.min(100, Math.floor(percent)) };
  }
  if (event.type === HttpEventType.Response && event.body !== null) {
    return { kind: 'accepted', document: event.body };
  }
  return null;
}
