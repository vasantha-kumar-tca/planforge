import { inject } from '@angular/core';
import { type CanActivateFn, RedirectCommand, Router } from '@angular/router';

/** The only fragment a link to the old "Skills and aliases" section of Resource pool can carry. */
export const OLD_SKILLS_SECTION_FRAGMENT = 'skills-aliases-heading';

/**
 * Skills and aliases moved from Resource pool to `/skills`. A bookmark or copied link of the old
 * section ends on the new page, and the redirect replaces the history entry so Back does not
 * bounce. Any other fragment is ignored and Resource pool opens.
 */
export const skillsFragmentGuard: CanActivateFn = (route) => {
  if (route.fragment !== OLD_SKILLS_SECTION_FRAGMENT) {
    return true;
  }
  return new RedirectCommand(inject(Router).parseUrl('/skills'), { replaceUrl: true });
};
