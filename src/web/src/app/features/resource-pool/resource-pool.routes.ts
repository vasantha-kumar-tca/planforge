import { type Routes } from '@angular/router';
import { ResourcePoolStore } from './data-access/resource-pool.store';
import { ResourcePoolPageComponent } from './pages/resource-pool-page/resource-pool-page.component';

/** The store is provided here, not in root, so its state lives and dies with the screen. */
export const RESOURCE_POOL_ROUTES: Routes = [
  {
    path: '',
    title: 'Resource pool · ReqMapper',
    providers: [ResourcePoolStore],
    component: ResourcePoolPageComponent,
  },
];
