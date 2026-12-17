import { describe, expect, it } from 'vitest';
import { groceryParts, groceryRelationships } from '../../testing/grocery-architecture.testing';
import { drawableArrows, drawableParts, toElkGraph } from './to-elk-graph';
import { type DiagramPart } from './architecture-scene.model';

function partIn(band: 'Delivery' | 'Services', id: string): DiagramPart {
  return {
    technology: 'xUnit',
    hasGap: false,
    node: {
      id,
      type: 'Container',
      name: id,
      description: '',
      band,
      order: 0,
      layer: id,
      containerKind: band === 'Delivery' ? 'Other' : 'Service',
      evidence: [],
    },
  };
}

describe('toElkGraph', () => {
  it('gives every band its own partition, people first and external systems last', () => {
    const graph = toElkGraph(groceryParts, groceryRelationships);
    const partitionOf = (id: string): string | undefined =>
      graph.children?.find((child) => child.id === id)?.layoutOptions?.[
        'elk.partitioning.partition'
      ];

    expect(['P1', 'C1', 'C3', 'C8', 'X1'].map(partitionOf)).toEqual(['0', '1', '2', '3', '4']);
  });

  it('leaves tooling out of the graph', () => {
    const parts = [...groceryParts, partIn('Delivery', 'Unit testing')];

    expect(drawableParts(parts)).toHaveLength(groceryParts.length);
    expect(toElkGraph(parts, groceryRelationships).children).toHaveLength(groceryParts.length);
  });

  it('sends one label-free edge per arrow in step order', () => {
    const graph = toElkGraph(groceryParts, [...groceryRelationships].reverse());

    expect(graph.edges?.map((edge) => edge.id)).toEqual(
      groceryRelationships.map((arrow) => `step-${String(arrow.step)}`),
    );
    expect(graph.edges?.every((edge) => edge.labels === undefined)).toBe(true);
  });

  it('drops an arrow to an unknown part and keeps the rest', () => {
    const arrows = drawableArrows(groceryParts, [
      ...groceryRelationships,
      { fromId: 'C3', toId: 'NOPE', label: 'Lost', step: 15 },
    ]);

    expect(arrows).toHaveLength(groceryRelationships.length);
  });

  it('keeps the order the server gave inside a band', () => {
    const graph = toElkGraph(groceryParts, groceryRelationships);

    expect(graph.children?.filter((_, index) => index >= 2 && index <= 3).map((c) => c.id)).toEqual(
      ['C1', 'C2'],
    );
  });

  it('sizes each caption from its text, taller with a gap pill', () => {
    const graph = toElkGraph(groceryParts, groceryRelationships);
    const heightOf = (id: string): number | undefined =>
      graph.children?.find((child) => child.id === id)?.labels?.[0].height;

    expect(heightOf('C10')).toBeGreaterThan(heightOf('C9') ?? 0);
  });
});
