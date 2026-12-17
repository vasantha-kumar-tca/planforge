import type { ElkNode } from 'elkjs/lib/elk-api';
import { type DiagramPart, type Scene } from './architecture-scene.model';
import { type DiagramRelationship } from '../../models/planning.model';
import { drawableArrows, drawableParts, toElkGraph } from './to-elk-graph';
import { toScene } from './to-scene';

/**
 * Lays the diagram out with ELK (ADR 0069). This is the only file that imports `elkjs`, and it does
 * so with a dynamic import, so the library is a separate chunk that the browser fetches only when a
 * diagram opens. ELK runs on the main thread: the graph has about thirty nodes and finishes in a few
 * milliseconds, so a Web Worker would only add code.
 */
export async function layoutArchitecture(
  parts: readonly DiagramPart[],
  relationships: readonly DiagramRelationship[],
): Promise<Scene> {
  const { default: Elk } = await import('elkjs/lib/elk.bundled.js');
  const layout: ElkNode = await new Elk().layout(toElkGraph(parts, relationships));
  return toScene(layout, drawableParts(parts), drawableArrows(parts, relationships));
}
