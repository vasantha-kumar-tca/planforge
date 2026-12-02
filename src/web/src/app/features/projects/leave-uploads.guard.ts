import { type CanDeactivateFn } from '@angular/router';
import { type ProjectFramePageComponent } from './pages/project-frame-page/project-frame-page.component';

/** Leaving the project stops running uploads, so the frame asks first (its own dialog). */
export const leaveUploadsGuard: CanDeactivateFn<ProjectFramePageComponent> = (frame) =>
  frame.canLeave();
