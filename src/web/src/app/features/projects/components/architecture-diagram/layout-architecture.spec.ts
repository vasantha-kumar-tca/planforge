import { beforeAll, describe, expect, it } from 'vitest';
import { groceryParts, groceryRelationships } from '../../testing/grocery-architecture.testing';
import { type Point, type Rect, type Scene } from './architecture-scene.model';
import { layoutArchitecture } from './layout-architecture';

const MARKER_RADIUS = 10;
/** The least room between two tier boxes, between a tile and its tier edge, and between tiles in a column. */
const MIN_TIER_GAP = 48;
const MIN_TIER_PADDING = 20;
const MIN_TILE_GAP = 48;

function overlap(left: Rect, right: Rect): boolean {
  return (
    left.x < right.x + right.width &&
    right.x < left.x + left.width &&
    left.y < right.y + right.height &&
    right.y < left.y + left.height
  );
}

function segmentCrosses(start: Point, end: Point, rect: Rect): boolean {
  const left = Math.min(start.x, end.x);
  const right = Math.max(start.x, end.x);
  const top = Math.min(start.y, end.y);
  const bottom = Math.max(start.y, end.y);
  return (
    left < rect.x + rect.width && right > rect.x && top < rect.y + rect.height && bottom > rect.y
  );
}

describe('layoutArchitecture with ELK on the grocery diagram', () => {
  let scene: Scene;

  beforeAll(async () => {
    scene = await layoutArchitecture(groceryParts, groceryRelationships);
  });

  it('lays the diagram out', () => {
    expect(scene.tiles).toHaveLength(14);
    expect(scene.arrows).toHaveLength(14);
  });

  it('gives the same scene for the same input', async () => {
    const again = await layoutArchitecture(groceryParts, groceryRelationships);

    expect(again).toEqual(scene);
  });

  it('is roomy: tier boxes keep a gap, tiles keep padding inside their tier and each other apart', () => {
    const boxes = [...scene.tiers.map((tier) => tier.box)].sort((a, b) => a.x - b.x);
    boxes.slice(1).forEach((box, index) => {
      expect(box.x - (boxes[index].x + boxes[index].width)).toBeGreaterThanOrEqual(MIN_TIER_GAP);
    });
    for (const tile of scene.tiles) {
      const tier = scene.tiers.find((candidate) => candidate.band === tile.band);
      if (tier !== undefined) {
        expect(tile.tile.x - tier.box.x).toBeGreaterThanOrEqual(MIN_TIER_PADDING);
        expect(
          tier.box.x + tier.box.width - (tile.tile.x + tile.tile.width),
        ).toBeGreaterThanOrEqual(MIN_TIER_PADDING);
      }
    }
    const tiles = scene.tiles.map((tile) => tile.tile);
    tiles.forEach((rect, index) => {
      tiles.slice(index + 1).forEach((other) => {
        const sameColumn = rect.x < other.x + other.width && other.x < rect.x + rect.width;
        if (sameColumn) {
          const gap = Math.max(other.y - (rect.y + rect.height), rect.y - (other.y + other.height));
          expect(gap).toBeGreaterThanOrEqual(MIN_TILE_GAP);
        }
      });
    });
  });

  it('draws the three tiers side by side, disjoint, with equal heights, inside the boundary', () => {
    const boxes = scene.tiers.map((tier) => tier.box);

    expect(scene.tiers.map((tier) => tier.title)).toEqual(['Clients', 'Application', 'Data']);
    expect(new Set(boxes.map((box) => box.height)).size).toBe(1);
    boxes.forEach((box, index) => {
      boxes.slice(index + 1).forEach((other) => {
        expect(overlap(box, other)).toBe(false);
      });
    });
    const boundary = scene.boundary;
    expect(boundary).not.toBeNull();
    for (const box of boxes) {
      expect(box.x).toBeGreaterThan(boundary?.x ?? Infinity);
      expect(box.x + box.width).toBeLessThan((boundary?.x ?? 0) + (boundary?.width ?? 0));
    }
  });

  it('keeps people and external systems outside the boundary', () => {
    const boundary = scene.boundary;
    for (const tile of scene.tiles.filter((t) => t.band === 'People' || t.band === 'External')) {
      expect(boundary !== null && overlap(boundary, tile.tile)).toBe(false);
      expect(boundary !== null && overlap(boundary, tile.label)).toBe(false);
    }
  });

  it('never lets tiles or captions overlap', () => {
    const rects = scene.tiles.flatMap((tile) => [tile.tile, tile.label]);
    rects.forEach((rect, index) => {
      rects.slice(index + 1).forEach((other) => {
        expect(overlap(rect, other)).toBe(false);
      });
    });
  });

  it('routes no arrow through a tile it does not touch', () => {
    for (const arrow of scene.arrows) {
      const others = scene.tiles.filter((t) => t.id !== arrow.fromId && t.id !== arrow.toId);
      arrow.points.slice(1).forEach((end, index) => {
        for (const tile of others) {
          expect(segmentCrosses(arrow.points[index], end, tile.tile)).toBe(false);
        }
      });
    }
  });

  it('keeps every step marker clear of tiles and of each other', () => {
    scene.arrows.forEach((arrow, index) => {
      for (const tile of scene.tiles) {
        expect(
          overlap(
            {
              x: arrow.marker.x - MARKER_RADIUS,
              y: arrow.marker.y - MARKER_RADIUS,
              width: 20,
              height: 20,
            },
            tile.tile,
          ),
        ).toBe(false);
      }
      scene.arrows.slice(index + 1).forEach((other) => {
        expect(
          Math.hypot(arrow.marker.x - other.marker.x, arrow.marker.y - other.marker.y),
        ).toBeGreaterThanOrEqual(2 * MARKER_RADIUS);
      });
    });
  });
});

describe('layoutArchitecture without people or external systems', () => {
  it('keeps the boundary and tier boxes inside the canvas', async () => {
    const containers = groceryParts.filter((part) => part.node.type === 'Container');
    const ids = new Set(containers.map((part) => part.node.id));
    const arrows = groceryRelationships.filter(
      (arrow) => ids.has(arrow.fromId) && ids.has(arrow.toId),
    );

    const scene = await layoutArchitecture(containers, arrows);

    expect(scene.boundary?.x).toBeGreaterThanOrEqual(0);
    expect(scene.tiers.length).toBeGreaterThan(0);
    for (const tier of scene.tiers) {
      expect(tier.box.x).toBeGreaterThanOrEqual(0);
    }
    for (const tile of scene.tiles) {
      expect(tile.label.x).toBeGreaterThanOrEqual(0);
    }
  });
});
