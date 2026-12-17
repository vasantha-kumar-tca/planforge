import type { ElkExtendedEdge, ElkNode } from 'elkjs/lib/elk-api';
import {
  type DiagramPart,
  type DrawableArrow,
  LABEL_WIDTH,
  PARTITION_OF_BAND,
  TILE_SIZE,
} from './architecture-scene.model';
import { type DiagramRelationship } from '../../models/planning.model';

/** Characters of the bold name or the technology that fit one line of the 96 px caption. */
const CHARS_PER_LINE = 13;
const MAX_LINES = 2;
const LINE_HEIGHT = 16;
/** The space between the tile and the name. */
const NAME_MARGIN = 6;
/** The "Gap" pill: 20 px high with a 4 px margin above it. */
const GAP_PILL_HEIGHT = 24;

const PERSON_CAPTION = 'Person';
const EXTERNAL_CAPTION = 'External system';

/** ELK layered with one column group per tier (ADR 0069). Same input, same output: the seed is fixed. */
const LAYOUT_OPTIONS: Readonly<Record<string, string>> = {
  'elk.algorithm': 'layered',
  'elk.direction': 'RIGHT',
  'elk.partitioning.activate': 'true',
  'elk.edgeRouting': 'ORTHOGONAL',
  'elk.layered.considerModelOrder.strategy': 'NODES_AND_EDGES',
  'elk.layered.cycleBreaking.strategy': 'GREEDY_MODEL_ORDER',
  'elk.randomSeed': '1',
  'elk.spacing.nodeNode': '64',
  'elk.layered.spacing.nodeNodeBetweenLayers': '96',
  'elk.layered.spacing.edgeNodeBetweenLayers': '28',
  'elk.layered.spacing.edgeEdgeBetweenLayers': '28',
  'elk.spacing.edgeNode': '24',
  'elk.spacing.edgeEdge': '32',
};

function linesOf(text: string): number {
  return Math.min(MAX_LINES, Math.max(1, Math.ceil(text.length / CHARS_PER_LINE)));
}

function captionOf(part: DiagramPart): string {
  switch (part.node.type) {
    case 'Person':
      return PERSON_CAPTION;
    case 'ExternalSystem':
      return EXTERNAL_CAPTION;
    case 'Container':
      return part.technology ?? '';
  }
}

/** The height of the caption under a tile, estimated from the text so the same input gives the same size. */
export function captionHeightOf(part: DiagramPart): number {
  const lines = linesOf(part.node.name) + linesOf(captionOf(part));
  return lines * LINE_HEIGHT + NAME_MARGIN + (part.hasGap ? GAP_PILL_HEIGHT : 0);
}

/** The parts that sit in the diagram: tooling (Delivery band) is listed beside it, not drawn in it. */
export function drawableParts(parts: readonly DiagramPart[]): DiagramPart[] {
  return parts.filter((part) => PARTITION_OF_BAND[part.node.band] !== null);
}

/** The arrows both of whose ends are drawn, in step order; an arrow to an unknown part is dropped. */
export function drawableArrows(
  parts: readonly DiagramPart[],
  relationships: readonly DiagramRelationship[],
): DrawableArrow[] {
  const ids = new Set(drawableParts(parts).map((part) => part.node.id));
  return [...relationships]
    .sort((left, right) => left.step - right.step)
    .filter((arrow) => ids.has(arrow.fromId) && ids.has(arrow.toId))
    .map((arrow) => ({
      step: arrow.step,
      fromId: arrow.fromId,
      toId: arrow.toId,
      label: arrow.label,
    }));
}

function toElkNode(part: DiagramPart, partition: number): ElkNode {
  return {
    id: part.node.id,
    width: TILE_SIZE,
    height: TILE_SIZE,
    layoutOptions: {
      'elk.partitioning.partition': String(partition),
      'elk.nodeLabels.placement': 'OUTSIDE V_BOTTOM H_CENTER',
    },
    labels: [{ text: part.node.name, width: LABEL_WIDTH, height: captionHeightOf(part) }],
  };
}

/**
 * The ELK graph of the diagram: one 64 px node per person, container and external system, with the
 * caption as an outside label, and one edge per drawable arrow without a label. Nodes follow the
 * band and order the server gave them, edges follow the steps, so ELK keeps that order.
 */
export function toElkGraph(
  parts: readonly DiagramPart[],
  relationships: readonly DiagramRelationship[],
): ElkNode {
  const nodes = drawableParts(parts)
    .map((part) => ({ part, partition: PARTITION_OF_BAND[part.node.band] ?? 0 }))
    .sort(
      (left, right) =>
        left.partition - right.partition || left.part.node.order - right.part.node.order,
    );
  const edges: ElkExtendedEdge[] = drawableArrows(parts, relationships).map((arrow) => ({
    id: edgeId(arrow),
    sources: [arrow.fromId],
    targets: [arrow.toId],
  }));
  return {
    id: 'architecture',
    layoutOptions: { ...LAYOUT_OPTIONS },
    children: nodes.map(({ part, partition }) => toElkNode(part, partition)),
    edges,
  };
}

/** The id of the ELK edge of an arrow; the step is unique in a diagram. */
export function edgeId(arrow: DrawableArrow): string {
  return `step-${String(arrow.step)}`;
}
