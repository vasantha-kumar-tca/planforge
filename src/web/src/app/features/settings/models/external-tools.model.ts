/** What the startup check found. `NotConfigured` comes with no servers. */
export type ExternalToolsProbeState = 'NotConfigured' | 'Pending' | 'Running' | 'Completed';

export type ExternalToolServerStatus = 'Pending' | 'Reachable' | 'Unreachable';

/** The tools one agent may call on a server. */
export interface AgentToolGrant {
  agentName: string;
  agentDisplayName: string;
  tools: string[];
}

/** One external tool server; `host` is the host name only. `reason` is fixed copy from the API. */
export interface ExternalToolServerStatusItem {
  name: string;
  displayName: string;
  host: string;
  isOn: boolean;
  status: ExternalToolServerStatus;
  reason: string | null;
  checkedAt: string | null;
  agents: AgentToolGrant[];
  missingTools: string[];
}

/** Response of `GET /api/integrations/external-tools`. */
export interface ExternalToolsStatusResponse {
  probe: ExternalToolsProbeState;
  servers: ExternalToolServerStatusItem[];
}
