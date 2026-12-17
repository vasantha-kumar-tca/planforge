import { type ArchitectureView, type TechChoice } from '../models/planning.model';

/** The diagram of a new blueprint: one container per choice, no people or arrows. */
export function architectureOf(choices: readonly TechChoice[]): ArchitectureView {
  return {
    legacy: false,
    relationships: [],
    nodes: choices.map((choice, index) => ({
      id: `C${String(index + 1)}`,
      type: 'Container',
      name: choice.layer,
      description: `Responsibility of ${choice.layer}`,
      band: 'Services',
      order: index,
      layer: choice.layer,
      containerKind: 'Service',
      evidence: [],
    })),
  };
}
