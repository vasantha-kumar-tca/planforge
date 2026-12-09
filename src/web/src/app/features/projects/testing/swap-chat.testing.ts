import { type SwapChatView } from '../data-access/swap-suggestions.store';

/** An empty swap suggestion conversation; override what a test needs. */
export function swapChatView(overrides: Partial<SwapChatView> = {}): SwapChatView {
  return {
    entries: [],
    asking: false,
    remainingTurns: null,
    limitReached: false,
    messageError: null,
    ...overrides,
  };
}
