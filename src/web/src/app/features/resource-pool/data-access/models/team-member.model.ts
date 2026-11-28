/** One skill of a team member, as the API sends and accepts it (plan section 3.6). */
export interface MemberSkill {
  name: string;
  proficiency: number;
}

export interface TeamMember {
  id: string;
  name: string;
  weeklyCapacityHours: number;
  skills: MemberSkill[];
}

/** `weeklyCapacityHours` may be left out: the API then applies the planning policy's default. */
export interface AddTeamMemberRequest {
  name: string;
  weeklyCapacityHours?: number;
  skills: MemberSkill[];
}

export interface UpdateTeamMemberRequest {
  name: string;
  weeklyCapacityHours: number;
  skills: MemberSkill[];
}
