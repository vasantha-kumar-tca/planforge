import { type BlueprintChatView } from '../data-access/blueprint-discussion.store';
import { type ProposedBlueprintChange } from '../models/planning.model';

/** A proposed change with holders; override what a test needs. */
export function proposedChange(
  overrides: Partial<ProposedBlueprintChange> = {},
): ProposedBlueprintChange {
  return {
    layer: 'Hosting',
    currentTechnology: 'Kubernetes',
    technology: 'Azure Container Apps',
    skillName: 'Azure',
    reason: 'Runs containers without managing a cluster.',
    poolHolderCount: 3,
    originIfAccepted: 'PoolAligned',
    potentialGap: false,
    ...overrides,
  };
}

/** An empty blueprint discussion; override what a test needs. */
export function blueprintChatView(overrides: Partial<BlueprintChatView> = {}): BlueprintChatView {
  return {
    entries: [],
    asking: false,
    remainingTurns: 8,
    turnsFromServer: false,
    limitReached: false,
    maxMessageCharacters: 500,
    messageError: null,
    ...overrides,
  };
}
