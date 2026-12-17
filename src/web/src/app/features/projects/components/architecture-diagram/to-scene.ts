import type { ElkExtendedEdge, ElkNode } from 'elkjs/lib/elk-api';
import {
  type DiagramPart,
  type DrawableArrow,
  LABEL_WIDTH,
  type Point,
  type Rect,
  type Scene,
  type SceneArrow,
  type SceneTier,
  type SceneTile,
  TILE_SIZE,
  type TierBand,
} from './architecture-scene.model';
import { captionHeightOf, edgeId } from './to-elk-graph';

/** Where the topmost tile sits: below the tier titles. */
const FIRST_ROW_TOP = 72;
/** The tier boxes start here, below the boundary's title. */
const TIER_TOP = 32;
const TIER_PADDING = 20;
const BOUNDARY_PADDING = 12;
const CANVAS_BOTTOM_MARGIN = 8;

const MARKER_RADIUS = 10;
/** Room kept between a marker and a tile, a caption or another marker. */
const MARKER_CLEARANCE = 3;
/** Where a marker goes on a segment, in order of preference. */
const MARKER_FRACTIONS: readonly number[] = [0.5, 0.35, 0.65, 0.2, 0.8];
const HEAD_LENGTH = 7;
const HEAD_HALF_WIDTH = 4.5;

const TIERS: readonly { readonly band: TierBand; readonly title: string; readonly icon: string }[] =
  [
    { band: 'Front', title: 'Clients', icon: 'Monitor' },
    { band: 'Services', title: 'Application', icon: 'Server' },
    { band: 'Data', title: 'Data', icon: 'Cylinder' },
  ];

const NO_SHIFT: Point = { x: 0, y: 0 };
const EMPTY_SCENE: Scene = {
  width: 0,
  height: 0,
  boundary: null,
  tiers: [],
  tiles: [],
  arrows: [],
};

function unionOf(rects: readonly Rect[]): Rect {
  const left = Math.min(...rects.map((rect) => rect.x));
  const top = Math.min(...rects.map((rect) => rect.y));
  const right = Math.max(...rects.map((rect) => rect.x + rect.width));
  const bottom = Math.max(...rects.map((rect) => rect.y + rect.height));
  return { x: left, y: top, width: right - left, height: bottom - top };
}

function tileOf(part: DiagramPart, node: ElkNode, shift: Point): SceneTile {
  const tile: Rect = {
    x: (node.x ?? 0) + shift.x,
    y: (node.y ?? 0) + shift.y,
    width: TILE_SIZE,
    height: TILE_SIZE,
  };
  return {
    id: part.node.id,
    type: part.node.type,
    band: part.node.band,
    tile,
    label: {
      x: tile.x - (LABEL_WIDTH - TILE_SIZE) / 2,
      y: tile.y + TILE_SIZE,
      width: LABEL_WIDTH,
      height: captionHeightOf(part),
    },
  };
}

function footprintOf(tile: SceneTile): Rect {
  return unionOf([tile.tile, tile.label]);
}

/** The ELK edge's corners in scene coordinates: start, bends, end. */
function pointsOf(edge: ElkExtendedEdge | undefined, shift: Point): Point[] {
  const section = edge?.sections?.[0];
  if (section === undefined) {
    return [];
  }
  return [section.startPoint, ...(section.bendPoints ?? []), section.endPoint].map((point) => ({
    x: point.x + shift.x,
    y: point.y + shift.y,
  }));
}

function pointsTextOf(points: readonly Point[]): string {
  return points.map((point) => `${String(point.x)},${String(point.y)}`).join(' ');
}

function headOf(points: readonly Point[]): string {
  const end = points[points.length - 1];
  const before = points[points.length - 2];
  const dx = Math.sign(end.x - before.x);
  const dy = Math.sign(end.y - before.y);
  const back = { x: end.x - dx * HEAD_LENGTH, y: end.y - dy * HEAD_LENGTH };
  const side = { x: -dy * HEAD_HALF_WIDTH, y: dx * HEAD_HALF_WIDTH };
  return `M${String(back.x + side.x)} ${String(back.y + side.y)} L${String(end.x)} ${String(end.y)} L${String(back.x - side.x)} ${String(back.y - side.y)}`;
}

function touches(point: Point, rect: Rect): boolean {
  const reach = MARKER_RADIUS + MARKER_CLEARANCE;
  return (
    point.x > rect.x - reach &&
    point.x < rect.x + rect.width + reach &&
    point.y > rect.y - reach &&
    point.y < rect.y + rect.height + reach
  );
}

function candidatesOf(points: readonly Point[]): Point[] {
  const segments = points
    .slice(1)
    .map((end, index) => ({ start: points[index], end }))
    .map((segment) => ({
      ...segment,
      length: Math.abs(segment.end.x - segment.start.x) + Math.abs(segment.end.y - segment.start.y),
    }))
    .sort((left, right) => right.length - left.length);
  return MARKER_FRACTIONS.flatMap((fraction) =>
    segments.map((segment) => ({
      x: segment.start.x + (segment.end.x - segment.start.x) * fraction,
      y: segment.start.y + (segment.end.y - segment.start.y) * fraction,
    })),
  );
}

/**
 * The first place on the arrow's lines for its step marker that clears every tile, caption and
 * earlier marker: the midpoint of the longest segment when it is free, then other segments and
 * other fractions in a fixed order. When none is free the preferred place is used.
 */
function placeMarker(
  points: readonly Point[],
  obstacles: readonly Rect[],
  placed: readonly Point[],
): Point {
  const candidates = candidatesOf(points);
  const free = candidates.find(
    (candidate) =>
      obstacles.every((rect) => !touches(candidate, rect)) &&
      placed.every(
        (other) =>
          Math.hypot(other.x - candidate.x, other.y - candidate.y) >= 2 * MARKER_RADIUS + 2,
      ),
  );
  return free ?? candidates[0];
}

function tiersOf(tiles: readonly SceneTile[]): SceneTier[] {
  const footprints = new Map<TierBand, Rect[]>();
  for (const tile of tiles) {
    if (tile.band === 'Front' || tile.band === 'Services' || tile.band === 'Data') {
      footprints.set(tile.band, [...(footprints.get(tile.band) ?? []), footprintOf(tile)]);
    }
  }
  const bottom = Math.max(...[...footprints.values()].flat().map((rect) => rect.y + rect.height));
  return TIERS.flatMap((tier) => {
    const rects = footprints.get(tier.band);
    if (rects === undefined) {
      return [];
    }
    const bounds = unionOf(rects);
    return [
      {
        band: tier.band,
        title: tier.title,
        icon: tier.icon,
        box: {
          x: bounds.x - TIER_PADDING,
          y: TIER_TOP,
          width: bounds.width + 2 * TIER_PADDING,
          height: bottom + TIER_PADDING - TIER_TOP,
        },
      },
    ];
  });
}

interface Frame {
  readonly tiers: SceneTier[];
  readonly boundary: Rect | null;
}

function boundaryOf(tiers: readonly SceneTier[]): Rect | null {
  if (tiers.length === 0) {
    return null;
  }
  const frame = unionOf(tiers.map((tier) => tier.box));
  return {
    x: frame.x - BOUNDARY_PADDING,
    y: 0,
    width: frame.width + 2 * BOUNDARY_PADDING,
    height: frame.y + frame.height + BOUNDARY_PADDING,
  };
}

function frameOf(tiles: readonly SceneTile[]): Frame {
  const tiers = tiersOf(tiles);
  return { tiers, boundary: boundaryOf(tiers) };
}

/** The left edge of every tile, caption, tier box and the boundary, so nothing is clipped at x < 0. */
function leftEdgesOf(tiles: readonly SceneTile[], frame: Frame): number[] {
  return [
    ...tiles.map((tile) => footprintOf(tile).x),
    ...frame.tiers.map((tier) => tier.box.x),
    ...(frame.boundary === null ? [] : [frame.boundary.x]),
  ];
}

/**
 * Turns ELK's answer into what the component draws: tiles with captions, equal-height tier boxes
 * inside one boundary, arrows with chevron heads and one step marker each. A pure function: the
 * same layout gives the same scene.
 */
export function toScene(
  layout: ElkNode,
  parts: readonly DiagramPart[],
  arrows: readonly DrawableArrow[],
): Scene {
  const nodes = new Map((layout.children ?? []).map((node) => [node.id, node] as const));
  const placed = parts.flatMap((part) => {
    const node = nodes.get(part.node.id);
    return node === undefined ? [] : [{ part, node }];
  });
  if (placed.length === 0) {
    return EMPTY_SCENE;
  }
  const unshifted = placed.map(({ part, node }) => tileOf(part, node, NO_SHIFT));
  const left = Math.min(...leftEdgesOf(unshifted, frameOf(unshifted)));
  const shift: Point = {
    x: -left,
    y: FIRST_ROW_TOP - Math.min(...unshifted.map((tile) => tile.tile.y)),
  };
  const tiles = placed.map(({ part, node }) => tileOf(part, node, shift));
  const { tiers, boundary } = frameOf(tiles);
  const edges = new Map((layout.edges ?? []).map((edge) => [edge.id, edge] as const));
  const obstacles = tiles.flatMap((tile) => [tile.tile, tile.label]);
  const placedMarkers: Point[] = [];
  const sceneArrows = arrows.flatMap((arrow): SceneArrow[] => {
    const points = pointsOf(edges.get(edgeId(arrow)), shift);
    if (points.length < 2) {
      return [];
    }
    const marker = placeMarker(points, obstacles, placedMarkers);
    placedMarkers.push(marker);
    return [{ ...arrow, points, pointsText: pointsTextOf(points), head: headOf(points), marker }];
  });
  const footprint = unionOf([...tiles.map(footprintOf), ...(boundary === null ? [] : [boundary])]);
  return {
    width: footprint.x + footprint.width,
    height: footprint.y + footprint.height + CANVAS_BOTTOM_MARGIN,
    boundary,
    tiers,
    tiles,
    arrows: sceneArrows,
  };
}
