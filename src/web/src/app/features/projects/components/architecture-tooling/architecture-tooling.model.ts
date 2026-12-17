import { type OriginTag } from '../../../../shared/ui/origin-tag/origin-tag';
import {
  type ArchitectureView,
  type ChoiceSwap,
  type DeliveryGroup,
  type TechChoice,
} from '../../models/planning.model';

/** One tooling choice (testing, CI/CD, hosting and so on), listed beside the diagram. */
export interface ToolingItem {
  /** The layer of the choice; a blueprint has one choice per layer. */
  readonly id: string;
  readonly layer: string;
  readonly technology: string;
  readonly group: DeliveryGroup;
  /** Null for a technology the user swapped in: it has no origin, only "Your choice". */
  readonly origin: OriginTag | null;
  readonly potentialGap: boolean;
}

/** The groups in the order they are shown. */
export const TOOLING_GROUPS: readonly { readonly group: DeliveryGroup; readonly title: string }[] =
  [
    { group: 'SourceAndCiCd', title: 'Source and CI/CD' },
    { group: 'Testing', title: 'Testing' },
    { group: 'HostingAndOps', title: 'Hosting and operations' },
    { group: 'Security', title: 'Security' },
    { group: 'OtherTooling', title: 'Other tooling' },
  ];

/**
 * The delivery nodes of a diagram joined with their choices and pending swaps. A node whose layer
 * has no choice is left out; a node without a group (a blueprint made before groups) is "Other tooling".
 */
export function toolingItemsOf(
  view: ArchitectureView,
  choices: readonly TechChoice[],
  swaps: readonly ChoiceSwap[],
): ToolingItem[] {
  const choiceByLayer = new Map(choices.map((choice) => [choice.layer, choice] as const));
  const swapByLayer = new Map(swaps.map((swap) => [swap.layer, swap] as const));
  return view.nodes
    .filter((node) => node.band === 'Delivery')
    .sort((left, right) => left.order - right.order)
    .flatMap((node) => {
      const choice = node.layer === null ? undefined : choiceByLayer.get(node.layer);
      if (choice === undefined) {
        return [];
      }
      const swap = swapByLayer.get(choice.layer);
      return [
        {
          id: choice.layer,
          layer: choice.layer,
          technology: swap?.technology ?? choice.technology,
          group: node.deliveryGroup ?? 'OtherTooling',
          origin: swap === undefined ? choice.origin : null,
          potentialGap: swap === undefined && choice.potentialGap,
        },
      ];
    });
}
