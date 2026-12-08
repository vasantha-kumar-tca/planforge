import {
  type ExternalCall,
  type ExternalCallRefusal,
  type ExternalCallStatus,
} from '../../models/planning.model';
import { type IconName } from '../../../../shared/ui/icon/icon';

const REFUSAL_TEXT: Readonly<Record<ExternalCallRefusal, string>> = {
  UrlNotAllowed: 'host not allowed',
  BudgetUsedUp: 'call limit for this step reached',
  ArgumentTooLong: 'request too long',
  HiddenCharacter: 'request contained hidden characters',
  UnsupportedArgument: 'request could not be checked',
};

const STATUS_ICON: Readonly<Record<ExternalCallStatus, IconName>> = {
  Running: 'more',
  Done: 'check',
  Refused: 'ban',
  Failed: 'warning',
  TimedOut: 'clock',
};

export function externalCallIcon(call: ExternalCall): IconName {
  return STATUS_ICON[call.status];
}

/** The sentence for one call, as the UX spec words it. Never includes a tool result. */
export function externalCallText(call: ExternalCall): string {
  const { agentDisplayName: agent, sourceDisplayName: source } = call;
  switch (call.status) {
    case 'Refused':
      return refusedText(call);
    case 'Failed':
      return `Failed: ${agent} could not reach ${source}`;
    case 'TimedOut':
      return `Timed out: ${source} did not answer ${agent} in time`;
    case 'Running':
    case 'Done':
      return workText(call, call.status === 'Running');
  }
}

function refusedText(call: ExternalCall): string {
  const reason = call.refusal === null ? 'request refused' : REFUSAL_TEXT[call.refusal];
  const base = `Refused: ${call.agentDisplayName}, ${call.sourceDisplayName}: ${reason}`;
  return call.target === null ? base : `${base} (${call.target})`;
}

function workText(call: ExternalCall, running: boolean): string {
  const { agentDisplayName: agent, sourceDisplayName: source, target } = call;
  if (call.toolKind === 'Search') {
    const phrase = target === null ? '' : `: "${target}"`;
    return running
      ? `${agent} is searching ${source}${phrase}`
      : `${agent} searched ${source}${phrase}`;
  }
  if (call.toolKind === 'Fetch') {
    const path = target === null ? '' : `: ${target}`;
    return running
      ? `${agent} is fetching from ${source}${path}`
      : `${agent} read a page on ${source}${path}`;
  }
  return `${agent} called ${source} (${call.toolName})`;
}
