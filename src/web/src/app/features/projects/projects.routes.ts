import { type Routes } from '@angular/router';
import { DocumentAnnouncer } from './data-access/document-announcer.store';
import { ProjectFormStore } from './data-access/project-form.store';
import { ProjectsStore } from './data-access/projects.store';
import { leaveUploadsGuard } from './leave-uploads.guard';
import { ProjectDetailPageComponent } from './pages/project-detail-page/project-detail-page.component';
import { ProjectsPageComponent } from './pages/projects-page/projects-page.component';

/**
 * The stores both screens share are provided on the parent route. The stores of one open project
 * (rows, uploads, live progress) are provided by the detail page itself, so they end with it.
 */
export const PROJECTS_ROUTES: Routes = [
  {
    path: '',
    providers: [ProjectFormStore, ProjectsStore, DocumentAnnouncer],
    children: [
      { path: '', title: 'Projects · ReqMapper', component: ProjectsPageComponent },
      {
        path: ':projectId',
        title: 'Project · ReqMapper',
        component: ProjectDetailPageComponent,
        canDeactivate: [leaveUploadsGuard],
      },
    ],
  },
];
