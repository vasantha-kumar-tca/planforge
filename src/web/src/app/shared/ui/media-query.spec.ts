import {
  EnvironmentInjector,
  createEnvironmentInjector,
  runInInjectionContext,
} from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MEDIUM_AND_UP_QUERY, matchesMedia } from './media-query';
import { registeredMediaListenerCount, setViewport } from './testing/viewport.testing';

describe('matchesMedia', () => {
  afterEach(() => {
    setViewport('narrow');
  });

  it('is true when the query matches', () => {
    setViewport('wide');

    const matches = TestBed.runInInjectionContext(() => matchesMedia(MEDIUM_AND_UP_QUERY));

    expect(matches()).toBe(true);
  });

  it('is false when the query does not match', () => {
    setViewport('narrow');

    const matches = TestBed.runInInjectionContext(() => matchesMedia(MEDIUM_AND_UP_QUERY));

    expect(matches()).toBe(false);
  });

  it('follows the viewport when it changes after creation', () => {
    setViewport('narrow');
    const matches = TestBed.runInInjectionContext(() => matchesMedia(MEDIUM_AND_UP_QUERY));

    setViewport('wide');
    expect(matches()).toBe(true);

    setViewport('narrow');
    expect(matches()).toBe(false);
  });

  it('stops following the viewport once its injector is destroyed', () => {
    setViewport('narrow');
    const baseline = registeredMediaListenerCount();
    const injector = createEnvironmentInjector([], TestBed.inject(EnvironmentInjector));
    const matches = runInInjectionContext(injector, () => matchesMedia(MEDIUM_AND_UP_QUERY));
    expect(registeredMediaListenerCount()).toBe(baseline + 1);

    injector.destroy();
    setViewport('wide');

    expect(registeredMediaListenerCount()).toBe(baseline);
    expect(matches()).toBe(false);
  });
});
