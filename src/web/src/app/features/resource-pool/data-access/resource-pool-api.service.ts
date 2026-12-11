import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import {
  type AddTeamMemberRequest,
  type TeamMember,
  type UpdateTeamMemberRequest,
} from './models/team-member.model';
import { type Team } from './models/team.model';
import { type TeamMemberRules } from './models/team-member-rules.model';
import {
  type PoolSkillsResponse,
  type SkillAliasGroup,
  type SkillAliasGroupRequest,
  type SkillAliasSuggestionsResponse,
} from '../models/skill-alias.model';

const RESOURCE_POOL_URL = '/api/resource-pool';
const TEAMS_URL = `${RESOURCE_POOL_URL}/teams`;
const ALIAS_GROUPS_URL = `${RESOURCE_POOL_URL}/skill-alias-groups`;

/** The Resource Pool HTTP calls (Day 1 plan section 3.4, skill aliases plan section 3). No state and no error handling: the store does that. */
@Injectable({ providedIn: 'root' })
export class ResourcePoolApiService {
  private readonly http = inject(HttpClient);

  listMembers(): Observable<TeamMember[]> {
    return this.http.get<TeamMember[]>(`${RESOURCE_POOL_URL}/members`);
  }

  getRules(): Observable<TeamMemberRules> {
    return this.http.get<TeamMemberRules>(`${RESOURCE_POOL_URL}/member-rules`);
  }

  addMember(request: AddTeamMemberRequest): Observable<TeamMember> {
    return this.http.post<TeamMember>(`${RESOURCE_POOL_URL}/members`, request);
  }

  updateMember(id: string, request: UpdateTeamMemberRequest): Observable<TeamMember> {
    return this.http.put<TeamMember>(`${RESOURCE_POOL_URL}/members/${id}`, request);
  }

  deleteMember(id: string): Observable<null> {
    return this.http.delete<null>(`${RESOURCE_POOL_URL}/members/${id}`);
  }

  listTeams(): Observable<Team[]> {
    return this.http.get<Team[]>(TEAMS_URL);
  }

  createTeam(name: string): Observable<Team> {
    return this.http.post<Team>(TEAMS_URL, { name });
  }

  renameTeam(id: string, name: string): Observable<Team> {
    return this.http.put<Team>(`${TEAMS_URL}/${id}`, { name });
  }

  deleteTeam(id: string): Observable<null> {
    return this.http.delete<null>(`${TEAMS_URL}/${id}`);
  }

  /** Makes the team's members exactly `memberIds`: listed members move here, the others get no team. */
  setTeamMembers(id: string, memberIds: readonly string[]): Observable<Team> {
    return this.http.put<Team>(`${TEAMS_URL}/${id}/members`, { memberIds });
  }

  getPoolSkills(): Observable<PoolSkillsResponse> {
    return this.http.get<PoolSkillsResponse>(`${RESOURCE_POOL_URL}/skills`);
  }

  listAliasGroups(): Observable<SkillAliasGroup[]> {
    return this.http.get<SkillAliasGroup[]>(ALIAS_GROUPS_URL);
  }

  createAliasGroup(request: SkillAliasGroupRequest): Observable<SkillAliasGroup> {
    return this.http.post<SkillAliasGroup>(ALIAS_GROUPS_URL, request);
  }

  updateAliasGroup(id: string, request: SkillAliasGroupRequest): Observable<SkillAliasGroup> {
    return this.http.put<SkillAliasGroup>(`${ALIAS_GROUPS_URL}/${id}`, request);
  }

  deleteAliasGroup(id: string): Observable<null> {
    return this.http.delete<null>(`${ALIAS_GROUPS_URL}/${id}`);
  }

  confirmAliasGroup(id: string): Observable<SkillAliasGroup> {
    return this.http.post<SkillAliasGroup>(`${ALIAS_GROUPS_URL}/${id}/confirm`, null);
  }

  rejectAliasGroup(id: string): Observable<SkillAliasGroup> {
    return this.http.post<SkillAliasGroup>(`${ALIAS_GROUPS_URL}/${id}/reject`, null);
  }

  suggestAliases(): Observable<SkillAliasSuggestionsResponse> {
    return this.http.post<SkillAliasSuggestionsResponse>(`${ALIAS_GROUPS_URL}/suggestions`, null);
  }
}
