import { type Routes } from '@angular/router';
import { ResourcePoolStatusStore } from './data-access/resource-pool-status.store';
import { ResourcePoolStore } from './data-access/resource-pool.store';
import { SkillAliasStore } from './data-access/skill-alias.store';
import { ResourcePoolPageComponent } from './pages/resource-pool-page/resource-pool-page.component';

/** The stores are provided here, not in root, so their state lives and dies with the screen. */
export const RESOURCE_POOL_ROUTES: Routes = [
  {
    path: '',
    title: 'Resource pool · ReqMapper',
    providers: [ResourcePoolStatusStore, SkillAliasStore, ResourcePoolStore],
    component: ResourcePoolPageComponent,
  },
];
