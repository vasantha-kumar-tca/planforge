import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type ProjectDetail } from '../models/project.model';
import { type AnnouncementKind, DocumentAnnouncer } from './document-announcer.store';
import { DocumentLiveProgressStore } from './document-live-progress.store';
import { isProcessing, rowFromDocument } from './document-row';
import { DocumentRowsStore } from './document-rows.store';
import { isNotFound } from './project-errors';
import { ProjectsApiService } from './projects-api.service';
import {
  documentAlreadyDeletedMessage,
  documentDeleteFailedMessage,
  documentDeletedAnnouncement,
  projectSavedMessage,
} from './projects-messages';
import { type DeleteOutcome, type LoadStatus } from './projects-outcomes';

interface ProjectDetailState {
  readonly project: Omit<ProjectDetail, 'documents'> | null;
  readonly loadStatus: LoadStatus;
  readonly isDeleting: boolean;
  readonly deleteError: string | null;
}

const INITIAL_STATE: ProjectDetailState = {
  project: null,
  loadStatus: 'idle',
  isDeleting: false,
  deleteError: null,
};

/**
 * The project detail screen's state: the project itself and deleting a document. The rows of the
 * Documents list live in `DocumentRowsStore`; adding documents is `DocumentIntakeStore`'s job and
 * live progress is `DocumentLiveProgressStore`'s. Provided by the feature route.
 */
@Injectable()
export class ProjectDetailStore {
  private readonly api = inject(ProjectsApiService);
  private readonly rows = inject(DocumentRowsStore);
  private readonly live = inject(DocumentLiveProgressStore);
  private readonly announcer = inject(DocumentAnnouncer);
  private readonly state = signal<ProjectDetailState>(INITIAL_STATE);

  readonly project = computed(() => this.state().project);
  readonly loadStatus = computed(() => this.state().loadStatus);
  readonly isDeleting = computed(() => this.state().isDeleting);
  readonly deleteError = computed(() => this.state().deleteError);

  /** Loads the project and its documents, then follows every document that is still processing. */
  async load(projectId: string): Promise<void> {
    this.live.stopAll();
    this.patch({ loadStatus: 'loading' });
    try {
      const { documents, ...project } = await firstValueFrom(this.api.getProject(projectId));
      this.rows.replaceAll(documents.map((document) => rowFromDocument(document)));
      this.patch({ project, loadStatus: 'loaded' });
      this.live.watchProcessing(project.id);
    } catch (error: unknown) {
      this.patch({ loadStatus: isNotFound(error) ? 'notFound' : 'failed' });
    }
  }

  /** Shows the project the person just saved in the dialog. */
  applySaved(saved: ProjectDetail): void {
    const { id, name, durationWeeks, createdAt, updatedAt } = saved;
    this.patch({ project: { id, name, durationWeeks, createdAt, updatedAt } });
    this.announcer.announce(projectSavedMessage(saved.name), 'success');
  }

  /** Deletes a stored document; a document still processing is stopped by the API (decision D3). */
  async deleteDocument(key: string): Promise<DeleteOutcome> {
    const row = this.rows.find(key);
    const projectId = this.project()?.id;
    const documentId = row?.documentId;
    if (
      row === undefined ||
      documentId === null ||
      documentId === undefined ||
      projectId === undefined
    ) {
      return 'alreadyGone';
    }
    this.patch({ isDeleting: true, deleteError: null });
    this.live.stop(key);
    try {
      await firstValueFrom(this.api.deleteDocument(projectId, documentId));
      return this.finishDelete(
        key,
        documentDeletedAnnouncement(row.fileName),
        'success',
        'deleted',
      );
    } catch (error: unknown) {
      if (isNotFound(error)) {
        return this.finishDelete(
          key,
          documentAlreadyDeletedMessage(row.fileName),
          'notice',
          'alreadyGone',
        );
      }
      this.patch({ isDeleting: false, deleteError: documentDeleteFailedMessage(row.fileName) });
      if (isProcessing(row)) {
        this.live.watch(projectId, key);
      }
      return 'failed';
    }
  }

  clearDeleteError(): void {
    this.patch({ deleteError: null });
  }

  private finishDelete(
    key: string,
    announcement: string,
    kind: AnnouncementKind,
    outcome: DeleteOutcome,
  ): DeleteOutcome {
    this.rows.remove(key);
    this.patch({ isDeleting: false });
    this.announcer.announce(announcement, kind);
    return outcome;
  }

  private patch(change: Partial<ProjectDetailState>): void {
    this.state.update((current) => ({ ...current, ...change }));
  }
}
