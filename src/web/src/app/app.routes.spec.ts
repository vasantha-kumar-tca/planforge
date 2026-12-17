import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter, type Routes } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';

/**
 * The redirect is all this spec checks, so the lazy Projects feature is replaced by an empty
 * route. Loading the real feature imports its whole page graph, which is slow when the full
 * suite runs in parallel and made this spec time out intermittently.
 */
const routesWithoutProjectsFeature: Routes = routes.map((route) =>
  route.path === 'projects' ? { path: 'projects', children: [] } : route,
);

describe('app routes', () => {
  it('opens the Projects list when the app starts at /', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routesWithoutProjectsFeature)],
    });
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/');

    expect(TestBed.inject(Location).path()).toBe('/projects');
  });
});
