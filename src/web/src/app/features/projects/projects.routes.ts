import { type Routes } from '@angular/router';
import { DocumentAnnouncer } from './data-access/document-announcer.store';
import { ProjectFormStore } from './data-access/project-form.store';
import { ProjectsStore } from './data-access/projects.store';
import { leaveUploadsGuard } from './leave-uploads.guard';
import { BlueprintTabPageComponent } from './pages/blueprint-tab-page/blueprint-tab-page.component';
import { DocumentsTabPageComponent } from './pages/documents-tab-page/documents-tab-page.component';
import { PlanTabPageComponent } from './pages/plan-tab-page/plan-tab-page.component';
import { ProjectFramePageComponent } from './pages/project-frame-page/project-frame-page.component';
import { ProjectsPageComponent } from './pages/projects-page/projects-page.component';
import { projectDefaultTabGuard } from './project-default-tab.guard';
import { projectStepGuard } from './project-step.guard';

/**
 * The stores both screens share are provided on the parent route. The stores of one open project
 * (rows, uploads, live progress, planning) are provided by the frame page itself, so they end
 * with it and survive a switch between its tabs (ADR 0035). The tabs set no `title`: the frame
 * owns it ("{tab} · {project} · ReqMapper").
 */
export const PROJECTS_ROUTES: Routes = [
  {
    path: '',
    providers: [ProjectFormStore, ProjectsStore, DocumentAnnouncer],
    children: [
      { path: '', title: 'Projects · ReqMapper', component: ProjectsPageComponent },
      {
        path: ':projectId',
        component: ProjectFramePageComponent,
        canDeactivate: [leaveUploadsGuard],
        children: [
          { path: '', pathMatch: 'full', canActivate: [projectDefaultTabGuard], children: [] },
          { path: 'documents', component: DocumentsTabPageComponent },
          {
            path: 'blueprint',
            canActivate: [projectStepGuard],
            component: BlueprintTabPageComponent,
          },
          { path: 'plan', canActivate: [projectStepGuard], component: PlanTabPageComponent },
        ],
      },
    ],
  },
];
