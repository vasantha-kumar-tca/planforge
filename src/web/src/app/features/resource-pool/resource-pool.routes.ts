import { type Routes } from '@angular/router';
import { ResourcePoolStatusStore } from './data-access/resource-pool-status.store';
import { ResourcePoolStore } from './data-access/resource-pool.store';
import { TeamStore } from './data-access/team.store';
import { SkillAliasStore } from './data-access/skill-alias.store';
import { ResourcePoolPageComponent } from './pages/resource-pool-page/resource-pool-page.component';
import { SkillsPageComponent } from './pages/skills-page/skills-page.component';
import { skillsFragmentGuard } from './skills-fragment.guard';

/** The stores are provided here, not in root, so their state lives and dies with the screen. */
export const RESOURCE_POOL_ROUTES: Routes = [
  {
    path: '',
    title: 'Resource pool · ReqMapper',
    canActivate: [skillsFragmentGuard],
    providers: [ResourcePoolStatusStore, ResourcePoolStore, TeamStore],
    component: ResourcePoolPageComponent,
  },
];

/**
 * The Skills screen lives in this feature (same API service, models and status line) but is
 * loaded at the top-level path `/skills`. Opening it loads fresh counts every time.
 */
export const SKILLS_ROUTES: Routes = [
  {
    path: '',
    title: 'Skills · ReqMapper',
    providers: [ResourcePoolStatusStore, SkillAliasStore],
    component: SkillsPageComponent,
  },
];
