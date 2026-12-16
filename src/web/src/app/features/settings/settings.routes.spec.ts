import { SettingsStore } from './data-access/settings.store';
import { SettingsPageComponent } from './pages/settings-page/settings-page.component';
import { SETTINGS_ROUTES } from './settings.routes';

describe('SETTINGS_ROUTES', () => {
  it('serves the settings page with a route-level store', () => {
    const [route] = SETTINGS_ROUTES;

    expect(route.component).toBe(SettingsPageComponent);
    expect(route.providers).toEqual([SettingsStore]);
    expect(route.title).toBe('Settings · PlanForge');
  });
});
