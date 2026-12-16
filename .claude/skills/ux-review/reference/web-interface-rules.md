Adapted from https://github.com/vercel-labs/web-interface-guidelines@434b7f91364665f2f733b310ec54809bf8f37937 (command.md), MIT. Changed by PlanForge: trimmed and restated for an enterprise Angular tool.

# Web interface rules

Framework-neutral checks for previews and built screens. Report a breach as `file:line - rule`.

## Accessibility and focus

- `<button>` for actions, `<a href>` for navigation; never a clickable `<div>` or `<span>`.
- Semantic HTML before ARIA. Hierarchical headings, a skip link, `scroll-margin-top` on anchors.
- Icon-only buttons have an accessible name; decorative icons are `aria-hidden="true"`.
- Images have `alt` (`alt=""` if decorative). Every form control has a `<label>`.
- Async results (toasts, validation) are announced with `aria-live="polite"`.
- Every interactive element shows `:focus-visible`. Never `outline: none` without a replacement.
  Use `:focus-within` for compound controls.
- Sticky headers, footers and overlays never cover the focused element.
- Drag, swipe and pinch actions have a click and keyboard alternative.

## Forms

- Correct `type` and `inputmode`; meaningful `name` and `autocomplete`; never block paste.
- Labels are clickable; checkbox or radio and label share one hit target.
- Submit stays enabled until the request starts, then shows progress.
- Errors sit inline by the field and focus moves to the first one. Errors say how to fix it.
- Warn before leaving with unsaved changes. Destructive actions confirm or offer undo.

## Layout and content

- Flex and grid children that truncate need `min-width: 0`; long text wraps or truncates.
- Design empty states, and short, average and very long content.
- `font-variant-numeric: tabular-nums` for number columns. Balance headings with `text-wrap: balance`.
- Use `Intl.DateTimeFormat` and `Intl.NumberFormat`, never hard-coded formats.
- `<img>` has `width` and `height`; below-the-fold images use `loading="lazy"`.
- Full-bleed layouts respect `env(safe-area-inset-*)`. No accidental horizontal scrollbar.
- Filters, tabs and expanded panels that matter are reflected in the URL.

## States, motion, theming

- Buttons and links have hover; hover, active and focus are more prominent than rest.
- Honour `prefers-reduced-motion`. Animate `transform` and `opacity` only; never `transition: all`.
- Autoplay motion over 5 seconds has a pause control. Animations can be interrupted.
- Set `color-scheme: dark` for dark themes; style native `<select>` colours explicitly.

## Touch

- `touch-action: manipulation` on controls; `overscroll-behavior: contain` in modals and sheets.
- Use `autofocus` sparingly, on one primary input, on desktop only.

## Anti-patterns to flag

`user-scalable=no` or `maximum-scale=1`; blocked paste; `transition: all`; bare `outline: none`;
click handlers on non-interactive elements; images without dimensions; inputs without labels;
icon buttons without a name; hard-coded date or number formats; gesture-only actions.
