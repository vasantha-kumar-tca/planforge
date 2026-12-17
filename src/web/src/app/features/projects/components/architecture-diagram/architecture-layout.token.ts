import { InjectionToken } from '@angular/core';
import { layoutArchitecture } from './layout-architecture';

/**
 * The function that places the diagram. It is a token so a spec can make it fail: ELK accepts every
 * graph the component builds, so no input data reaches the error state.
 */
export const ARCHITECTURE_LAYOUT = new InjectionToken<typeof layoutArchitecture>(
  'ARCHITECTURE_LAYOUT',
  { providedIn: 'root', factory: () => layoutArchitecture },
);
