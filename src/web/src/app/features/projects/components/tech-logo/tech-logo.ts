import { GENERIC_ICONS } from './diagram-icons';
import { TECH_LOGOS, type TechLogo } from './tech-logos';

/**
 * The text colour of a tile, used for a brand mark that would fade into the tile. It is a value here, not a
 * token, because the contrast check needs its luminance and an SVG fill attribute cannot take var(). It
 * mirrors the light theme's --color-text in styles.scss; the tile is light in both themes.
 */
const TILE_TEXT_COLOUR = '#1a1530';
/** The tile is light in both themes; its relative luminance plus 0.05, as the contrast formula wants it. */
const TILE_LUMINANCE_PLUS_OFFSET = 1.05;
const LUMINANCE_OFFSET = 0.05;
/** Marks fainter than this ratio on the tile are drawn in the text colour. */
const MIN_MARK_CONTRAST = 2;
const GENERIC_VIEW_BOX = '0 0 24 24';
const GENERIC_FALLBACK = 'Box';

/** A logo ready to draw: a brand mark, or the generic outline icon of a kind or a delivery group. */
export interface ResolvedLogo {
  readonly viewBox: string;
  readonly svg: string;
  /** The fill of a one-colour brand mark; null for Azure art and for generic icons. */
  readonly fill: string | null;
  readonly isGeneric: boolean;
}

const ALIAS_INDEX: ReadonlyMap<string, TechLogo> = new Map(
  TECH_LOGOS.flatMap((logo) => logo.aliases.map((alias) => [alias, logo] as const)),
);

/** Lower case; anything but letters, digits and `.+#` becomes a space; spaces collapse. */
export function normaliseTechnology(technology: string): string {
  return technology
    .toLowerCase()
    .replace(/[^a-z0-9.+# ]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

/**
 * The logo a technology name selects: an exact alias first, then the leftmost run of whole words
 * that is an alias (the longest run at that position). Never asks the model.
 */
export function findTechLogo(technology: string): TechLogo | null {
  const normalised = normaliseTechnology(technology);
  const exact = ALIAS_INDEX.get(normalised);
  if (exact !== undefined) {
    return exact;
  }
  const words = normalised.split(' ');
  for (let start = 0; start < words.length; start++) {
    for (let end = words.length; end > start; end--) {
      const hit = ALIAS_INDEX.get(words.slice(start, end).join(' '));
      if (hit !== undefined) {
        return hit;
      }
    }
  }
  return null;
}

function channelLuminance(channel: number): number {
  const value = channel / 255;
  return value <= 0.03928 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
}

function luminanceOf(hex: string): number {
  const [red, green, blue] = [0, 2, 4].map((index) =>
    channelLuminance(Number.parseInt(hex.slice(index, index + 2), 16)),
  );
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
}

/** The brand colour on a light tile, or the text colour when the brand colour has under 2:1 contrast. */
export function markFillOnTile(brandHex: string): string {
  const contrast = TILE_LUMINANCE_PLUS_OFFSET / (luminanceOf(brandHex) + LUMINANCE_OFFSET);
  return contrast >= MIN_MARK_CONTRAST ? `#${brandHex}` : TILE_TEXT_COLOUR;
}

/**
 * The logo of a technology, or the generic icon of `fallback` (a container kind or a delivery
 * group) when the table has none. An unknown fallback shows a plain box.
 */
export function logoFor(technology: string, fallback: string | null): ResolvedLogo {
  const hit = findTechLogo(technology);
  if (hit !== null) {
    return {
      viewBox: hit.viewBox,
      svg: hit.svg,
      fill: hit.brandHex === undefined ? null : markFillOnTile(hit.brandHex),
      isGeneric: false,
    };
  }
  const key =
    fallback !== null && Object.hasOwn(GENERIC_ICONS, fallback) ? fallback : GENERIC_FALLBACK;
  return { viewBox: GENERIC_VIEW_BOX, svg: GENERIC_ICONS[key], fill: null, isGeneric: true };
}
