/**
 * One skill of a team member, as the API sends and accepts it (plan section 3.6).
 * `yearsOfExperience` is `null` when it is not recorded.
 */
export interface MemberSkill {
  name: string;
  proficiency: number;
  yearsOfExperience: number | null;
}

export interface TeamMember {
  id: string;
  name: string;
  weeklyCapacityHours: number;
  /** Total years of experience; `null` when it is not recorded. */
  yearsOfExperience: number | null;
  /** The team the member is in; `null` when the member has no team. */
  teamId: string | null;
  teamName: string | null;
  skills: MemberSkill[];
}

/** `weeklyCapacityHours` may be left out: the API then applies the planning policy's default. */
export interface AddTeamMemberRequest {
  name: string;
  weeklyCapacityHours?: number;
  /** Always sent; `null` when the field is blank. */
  yearsOfExperience: number | null;
  /** Always sent; `null` for no team. */
  teamId: string | null;
  skills: MemberSkill[];
}

export interface UpdateTeamMemberRequest {
  name: string;
  weeklyCapacityHours: number;
  /** Always sent; `null` clears the stored value (a PUT replaces the member). */
  yearsOfExperience: number | null;
  /** Always sent; `null` removes the member from its team. */
  teamId: string | null;
  skills: MemberSkill[];
}
