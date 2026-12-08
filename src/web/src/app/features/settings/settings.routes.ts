import { type Routes } from '@angular/router';
import { SettingsStore } from './data-access/settings.store';
import { SettingsPageComponent } from './pages/settings-page/settings-page.component';

/** The store is provided here, not in root, so its state lives and dies with the screen. */
export const SETTINGS_ROUTES: Routes = [
  {
    path: '',
    title: 'Settings · ReqMapper',
    providers: [SettingsStore],
    component: SettingsPageComponent,
  },
];
