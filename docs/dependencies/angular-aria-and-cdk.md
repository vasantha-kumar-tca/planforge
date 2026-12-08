# Angular Aria and the Angular CDK for themed dropdowns

- **Date**: 2026-12-08
- **For**: [plan: themed dropdowns](../plans/themed-dropdowns.md),
  [ADR 0045](../adr/0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md)
- **Verdict**: ADOPT WITH CONDITIONS, both packages, `src/web` `dependencies` only.

## Need

The app replaces every native `<select>` with a themed dropdown and adds a searchable combobox
(pick or type). Both must follow the ARIA 1.2 combobox and listbox patterns (arrow keys, Home and
End, type-ahead, Enter, Escape, Tab, `aria-activedescendant`), and their list must open inside
native modal `<dialog>`s whose body scrolls, without being clipped, and flip above the field when
there is no room below.

What we have today does not cover that. `shared/ui/overflow-menu/` places its menu with
`position: absolute`; inside a dialog body with `overflow: auto` such a list is clipped, and it
never flips. Writing our own would mean a listbox with active-descendant tracking, type-ahead
with a timeout, scroll-into-view, top-layer placement through the Popover API, viewport flip and
reposition on scroll: several hundred lines of focus and geometry code to test and keep correct.
CSS anchor positioning would remove part of the geometry code, but its browser support is still
uneven and it does nothing for the keyboard model.

## Packages

| Package | Version | Licence | Brings in | Role |
|---|---|---|---|---|
| `@angular/aria` | 22.3.x (same minor as `@angular/core`) | MIT | `tslib` | headless directives: `ngCombobox`, `ngComboboxPopup`, `ngComboboxWidget`, `ngListbox`, `ngOption`. They set roles, ARIA states, keyboard handling and active descendant. No styles. |
| `@angular/cdk` | 22.3.x (same minor) | MIT | `tslib`, `parse5` | peer of `@angular/aria`; we use only `@angular/cdk/overlay` (`cdkConnectedOverlay` with `usePopover: 'inline'`) to place the list. |

Evidence: [npm @angular/aria](https://www.npmjs.com/package/@angular/aria),
[npm @angular/cdk](https://www.npmjs.com/package/@angular/cdk),
[Angular Aria select guide](https://angular.dev/guide/aria/select),
[autocomplete guide](https://angular.dev/guide/aria/autocomplete),
[Combobox API](https://angular.dev/api/aria/combobox/Combobox).

## Maintenance

Both are published by the Angular team from `angular/components`, released with every Angular
release (weekly patches, a major every six months), with millions of weekly downloads for the
CDK. Angular Aria was a developer preview in v21; a third-party write-up reports it stable in v22
(the official release notes were not reachable when this was written; condition 3 checks it).

## Compatibility

`@angular/aria` 22.3.2 peers `@angular/cdk` 22.3.2 exactly and `@angular/core` `^22 || ^23`; the
CDK peers `@angular/core`, `common`, `forms`, `platform-browser` `^22 || ^23` and `rxjs` `^7.4`.
`src/web` has Angular `^22.2.0` and RxJS `~7.8`, so no conflict. The three must move together, so
updates run through `ng update @angular/core @angular/cdk @angular/aria`.

## Footprint

Only the imported entry points are bundled (`@angular/aria/combobox`, `@angular/aria/listbox`,
`@angular/cdk/overlay` and what they import). The developer reports the initial and lazy bundle
size change in `Checks:`; the CDK overlay adds one small global stylesheet
(`@angular/cdk/overlay-prebuilt.css`) that goes into the `styles` array of `angular.json`.

## Alternatives

- **Hand-rolled listbox and popover**: no dependency, but the keyboard model and placement are the
  parts most likely to be wrong and the most expensive to test. Rejected.
- **Angular Material `mat-select` / `mat-autocomplete`**: brings Material's look and theming system,
  which fights our tokens (overrides would need `::ng-deep`, which the rules forbid). Rejected.
- **Third-party headless libraries (for example Spartan, ng-select)**: smaller maintainer teams, own
  release cadence against Angular majors, or their own styles. Rejected.

## Conditions

1. Pin both with `npm install` at the installed `@angular/core` minor; never hand-edit the lock file.
2. Import only `@angular/aria/combobox`, `@angular/aria/listbox` and `@angular/cdk/overlay`, and
   only from `src/web/src/app/shared/ui/`. Feature code uses the `rm-` components.
3. The first developer step confirms in the installed version that the APIs are not marked
   experimental or developer preview, and that Home, End and type-ahead work in the listbox. If a
   key is missing, the wrapper component adds it (with a test); if the API is still a preview,
   stop and report before building on it.
4. The licence lines appear in the production build's `3rdpartylicenses.txt`.
