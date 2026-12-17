import { type DiagramBand, type DiagramNode } from '../../models/planning.model';

export interface Point {
  readonly x: number;
  readonly y: number;
}

export interface Rect extends Point {
  readonly width: number;
  readonly height: number;
}

/** The size of a tile: a logo on a square. */
export const TILE_SIZE = 64;
/** The width of the caption under a tile: name, technology and the gap pill. */
export const LABEL_WIDTH = 96;

/** The three tiers drawn as boxes inside the "Proposed solution" boundary, left to right. */
export type TierBand = 'Front' | 'Services' | 'Data';

/** One thing in the diagram, joined with what the choice behind it says. */
export interface DiagramPart {
  readonly node: DiagramNode;
  /** The technology the tile shows: a pending swap wins over the choice; null for a person or an external system. */
  readonly technology: string | null;
  /** True when the choice has a potential skill gap, which adds the "Gap" pill under the tile. */
  readonly hasGap: boolean;
}

/** An arrow of the diagram that both its ends exist for. */
export interface DrawableArrow {
  readonly step: number;
  readonly fromId: string;
  readonly toId: string;
  readonly label: string;
}

export interface SceneTile {
  readonly id: string;
  readonly type: DiagramNode['type'];
  readonly band: DiagramBand;
  /** The tile itself, 64 x 64. */
  readonly tile: Rect;
  /** The caption under the tile. */
  readonly label: Rect;
}

export interface SceneTier {
  readonly band: TierBand;
  readonly title: string;
  readonly icon: string;
  readonly box: Rect;
}

export interface SceneArrow {
  readonly step: number;
  readonly fromId: string;
  readonly toId: string;
  readonly label: string;
  /** The corners of the line from the source to the target; every segment is horizontal or vertical. */
  readonly points: readonly Point[];
  /** The same corners as an SVG `points` list, for a polyline. */
  readonly pointsText: string;
  /** The two strokes of the chevron at the target end, as an SVG path. */
  readonly head: string;
  /** The centre of the 20 px step marker. */
  readonly marker: Point;
}

export interface Scene {
  readonly width: number;
  readonly height: number;
  /** The dashed frame around the tiers; null when the diagram has no container. */
  readonly boundary: Rect | null;
  readonly tiers: readonly SceneTier[];
  readonly tiles: readonly SceneTile[];
  readonly arrows: readonly SceneArrow[];
}

/** The partition of each band for ELK: people, the three tiers, then external systems; tooling has none. */
export const PARTITION_OF_BAND: Readonly<Record<DiagramBand, number | null>> = {
  People: 0,
  Front: 1,
  Services: 2,
  Data: 3,
  External: 4,
  Delivery: null,
};
