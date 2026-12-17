/**
 * Outline icons of the architecture diagram, 24 x 24, stroke only (paths from Lucide, ISC licence). They stand in for a
 * logo and mark origin, gap and the person. Each is decorative: the text next to it carries the meaning.
 */

/** The generic icon of a container kind (`ContainerKind`), of a delivery group or of a diagram element. */
export const GENERIC_ICONS: Readonly<Record<string, string>> = {
  WebApp: '<rect x="2" y="4" width="20" height="16" rx="2"/><path d="M2 8h20M6 4v4M10 4v4"/>',
  MobileApp: '<rect x="5" y="2" width="14" height="20" rx="2"/><path d="M12 18h.01"/>',
  Api: '<rect x="2" y="2" width="20" height="8" rx="2"/><rect x="2" y="14" width="20" height="8" rx="2"/><path d="M6 6h.01M6 18h.01"/>',
  Service:
    '<rect x="4" y="4" width="16" height="16" rx="2"/><path d="M9 9h6v6H9zM9 1v3M15 1v3M9 20v3M15 20v3M20 9h3M20 14h3M1 9h3M1 14h3"/>',
  Database:
    '<ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M3 5v14a9 3 0 0 0 18 0V5"/><path d="M3 12a9 3 0 0 0 18 0"/>',
  Queue:
    '<path d="M22 12h-6l-2 3h-4l-2-3H2"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>',
  Cache: '<path d="M13 2 3 14h9l-1 8 10-12h-9z"/>',
  Identity:
    '<path d="M2.6 17.4A2 2 0 0 0 2 18.8V21a1 1 0 0 0 1 1h3a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h1a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h.2a2 2 0 0 0 1.4-.6l.8-.8a6.5 6.5 0 1 0-4-4z"/><circle cx="16.5" cy="7.5" r=".5"/>',
  FileStorage:
    '<path d="M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z"/>',
  External:
    '<circle cx="12" cy="12" r="10"/><path d="M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20M2 12h20"/>',
  SourceAndCiCd:
    '<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><circle cx="18" cy="9" r="3"/><path d="M6 9v6M18 12c0 4-6 3-9 5"/>',
  Testing:
    '<path d="M9 3h6M10 3v6.5L4.5 19a1.5 1.5 0 0 0 1.3 2h12.4a1.5 1.5 0 0 0 1.3-2L14 9.5V3M7 15h10"/>',
  HostingAndOps:
    '<rect x="2" y="3" width="20" height="8" rx="2"/><rect x="2" y="13" width="20" height="8" rx="2"/><path d="M6 7h.01M6 17h.01"/>',
  Security: '<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>',
  OtherTooling: '<path d="M14.7 6.3a4 4 0 0 0 5 5L22 14l-8 8-2.3-2.3a4 4 0 0 0-5-5L2 10l8-8z"/>',
  Server:
    '<rect x="2" y="3" width="20" height="8" rx="2"/><rect x="2" y="13" width="20" height="8" rx="2"/><path d="M6 7h.01M6 17h.01"/>',
  Monitor: '<rect x="2" y="3" width="20" height="14" rx="2"/><path d="M8 21h8M12 17v4"/>',
  Cylinder: '<ellipse cx="12" cy="5" rx="9" ry="3"/><path d="M3 5v14a9 3 0 0 0 18 0V5"/>',
  Box: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M3 9h18"/>',
};

/** A person: a head over shoulders, filled. */
export const PERSON_ICON =
  '<circle cx="12" cy="7" r="4.2"/><path d="M3.5 21.5c0-4.7 3.8-8 8.5-8s8.5 3.3 8.5 8z"/>';

/** Warning triangle of the "Gap" pill. */
export const GAP_ICON = '<path d="M12 3 2 20h20z"/><path d="M12 10v4M12 17h.01"/>';

/** The icon and word of each origin; `colour` names a diagram colour role in the component styles. */
export const ORIGIN_ICONS: Readonly<
  Record<string, { readonly colour: string; readonly path: string; readonly word: string }>
> = {
  Mandated: {
    colour: 'o-mandated',
    path: '<rect x="5" y="10.5" width="14" height="10" rx="1.5"/><path d="M8 10.5V7.5a4 4 0 0 1 8 0v3"/>',
    word: 'Mandated',
  },
  Preferred: {
    colour: 'o-preferred',
    path: '<path d="M12 3l2.7 5.5 6 .9-4.4 4.2 1 6L12 16.8 6.7 19.6l1-6L3.3 9.4l6-.9z"/>',
    word: 'Preferred',
  },
  PoolAligned: {
    colour: 'o-pool',
    path: '<path d="M4.5 12.5l4.8 4.8L19.5 7"/>',
    word: 'Pool-aligned',
  },
  YourChoice: {
    colour: 'o-your-choice',
    path: '<circle cx="12" cy="8" r="4"/><path d="M4 21c0-4.4 3.6-7 8-7s8 2.6 8 7"/>',
    word: 'Your choice',
  },
  Recommended: {
    colour: 'o-recommended',
    path: '<path d="M9 18h6M10 21h4M12 3a6.5 6.5 0 0 0-3.7 11.8c.4.4.7 1 .7 1.7h6c0-.7.3-1.3.7-1.7A6.5 6.5 0 0 0 12 3z"/>',
    word: 'Recommended',
  },
};

const ICON_MARKUP_BY_NAME = new Map<string, string>([
  ...Object.entries(GENERIC_ICONS),
  ...Object.entries(ORIGIN_ICONS).map(([name, origin]) => [name, origin.path] as const),
  ['Person', PERSON_ICON],
  ['Gap', GAP_ICON],
]);

/** The markup of a named icon: an origin, "Person", "Gap", or a generic icon of a kind or group; a plain box when unknown. */
export function iconMarkupOf(name: string): string {
  return ICON_MARKUP_BY_NAME.get(name) ?? GENERIC_ICONS['Box'];
}
