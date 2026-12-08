export type LlmProbeState = 'NotConfigured' | 'Running' | 'Completed';

export type LlmEndpointReachability = 'Pending' | 'Reachable' | 'Unreachable';

/** One model profile and the endpoint it uses. `reason` is fixed copy from the API. */
export interface LlmEndpointStatusItem {
  profile: string;
  endpoint: string;
  model: string;
  status: LlmEndpointReachability;
  failureKind: string | null;
  httpStatusCode: number | null;
  reason: string | null;
  checkedAt: string | null;
  durationMilliseconds: number | null;
}

/** Response of `GET /api/integrations/llm-endpoints`. */
export interface LlmEndpointStatusResponse {
  probe: LlmProbeState;
  endpoints: LlmEndpointStatusItem[];
}
