import { type ChoiceEvidence } from '../../models/planning.model';

/** One arrow of the diagram as a step of the flow: "n. From → To: label". */
export interface FlowLine {
  readonly step: number;
  readonly from: string;
  readonly to: string;
  readonly label: string;
}

/** A person or an external system, with the passages that name it. */
export interface ContextItem {
  readonly id: string;
  readonly name: string;
  readonly description: string;
  readonly evidence: readonly ChoiceEvidence[];
}
