import { type Routes } from '@angular/router';

/** Feature routes are lazy-loaded: each feature adds one loadChildren or loadComponent entry. */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'resource-pool' },
  {
    path: 'resource-pool',
    loadChildren: () =>
      import('./features/resource-pool/resource-pool.routes').then(
        (module) => module.RESOURCE_POOL_ROUTES,
      ),
  },
  {
    path: 'skills',
    loadChildren: () =>
      import('./features/resource-pool/resource-pool.routes').then(
        (module) => module.SKILLS_ROUTES,
      ),
  },
  {
    path: 'settings',
    loadChildren: () =>
      import('./features/settings/settings.routes').then((module) => module.SETTINGS_ROUTES),
  },
  {
    path: 'projects',
    loadChildren: () =>
      import('./features/projects/projects.routes').then((module) => module.PROJECTS_ROUTES),
  },
];
