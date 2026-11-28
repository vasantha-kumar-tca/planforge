import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable } from 'rxjs';
import {
  type AddTeamMemberRequest,
  type TeamMember,
  type UpdateTeamMemberRequest,
} from './models/team-member.model';
import { type TeamMemberRules } from './models/team-member-rules.model';

const RESOURCE_POOL_URL = '/api/resource-pool';

/** The Resource Pool HTTP calls (plan section 3.4). No state and no error handling: the store does that. */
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
}
