import { type CanDeactivateFn } from '@angular/router';
import { type ProjectDetailPageComponent } from './pages/project-detail-page/project-detail-page.component';

/** Leaving the project page stops running uploads, so the page asks first (its own dialog). */
export const leaveUploadsGuard: CanDeactivateFn<ProjectDetailPageComponent> = (page) =>
  page.canLeave();
