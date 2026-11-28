// The skill alias DTOs, exactly as the API sends and accepts them (plan skill-aliases, section 3).

export type SkillAliasGroupStatus = 'Suggested' | 'Confirmed' | 'Rejected';

export interface SkillAliasGroupRequest {
  readonly canonicalName: string;
  readonly aliases: readonly string[];
}

export interface SkillAliasGroup {
  readonly id: string;
  readonly canonicalName: string;
  readonly aliases: readonly string[];
  readonly status: SkillAliasGroupStatus;
}

export interface PoolSkill {
  readonly name: string;
  readonly holderCount: number;
  readonly aliasGroupId: string | null;
  readonly aliases: readonly string[];
}

export interface PoolSkillsResponse {
  readonly skills: readonly PoolSkill[];
}

export interface SkillAliasSuggestionsResponse {
  readonly createdGroups: readonly SkillAliasGroup[];
  readonly consideredSkillCount: number;
  readonly discardedGroupCount: number;
}
