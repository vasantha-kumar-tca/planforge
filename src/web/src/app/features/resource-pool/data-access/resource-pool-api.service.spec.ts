import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type TeamMember, type UpdateTeamMemberRequest } from './models/team-member.model';
import { type SkillAliasGroup } from '../models/skill-alias.model';
import { ResourcePoolApiService } from './resource-pool-api.service';

const member: TeamMember = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Mei Lin',
  weeklyCapacityHours: 32,
  yearsOfExperience: null,
  teamId: null,
  teamName: null,
  skills: [{ name: 'Python', proficiency: 5, yearsOfExperience: null }],
};

describe('ResourcePoolApiService', () => {
  let api: ResourcePoolApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ResourcePoolApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('lists the members with GET /api/resource-pool/members', () => {
    let received: TeamMember[] = [];
    api.listMembers().subscribe((members) => {
      received = members;
    });

    const request = http.expectOne('/api/resource-pool/members');
    request.flush([member]);

    expect(request.request.method).toBe('GET');
    expect(received).toEqual([member]);
  });

  it('reads the rules with GET /api/resource-pool/member-rules', () => {
    api.getRules().subscribe();

    const request = http.expectOne('/api/resource-pool/member-rules');

    expect(request.request.method).toBe('GET');
    request.flush({});
  });

  it('adds a member with POST and the request as the body, hours included when given', () => {
    const body = {
      name: 'Mei Lin',
      weeklyCapacityHours: 37.25,
      yearsOfExperience: null,
      teamId: null,
      skills: member.skills,
    };
    api.addMember(body).subscribe();

    const request = http.expectOne('/api/resource-pool/members');

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush(member);
  });

  it('adds a member without hours when the request leaves them out', () => {
    api
      .addMember({ name: 'Mei Lin', yearsOfExperience: null, teamId: null, skills: member.skills })
      .subscribe();

    const request = http.expectOne('/api/resource-pool/members');

    expect(request.request.body).toEqual({
      name: 'Mei Lin',
      yearsOfExperience: null,
      teamId: null,
      skills: member.skills,
    });
    request.flush(member);
  });

  it('updates a member with PUT to its own URL', () => {
    const body: UpdateTeamMemberRequest = {
      name: 'Mei Lin',
      weeklyCapacityHours: 30,
      yearsOfExperience: null,
      teamId: null,
      skills: member.skills,
    };
    api.updateMember(member.id, body).subscribe();

    const request = http.expectOne(`/api/resource-pool/members/${member.id}`);

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(body);
    request.flush(member);
  });

  it('deletes a member with DELETE to its own URL', () => {
    api.deleteMember(member.id).subscribe();

    const request = http.expectOne(`/api/resource-pool/members/${member.id}`);

    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  describe('teams', () => {
    const teamsUrl = '/api/resource-pool/teams';
    const team = { id: '33333333-3333-3333-3333-333333333333', name: 'Payments', memberCount: 2 };

    it('lists the teams with GET', () => {
      let received: unknown = null;
      api.listTeams().subscribe((teams) => {
        received = teams;
      });

      const request = http.expectOne(teamsUrl);
      request.flush([team]);

      expect(request.request.method).toBe('GET');
      expect(received).toEqual([team]);
    });

    it('creates a team with POST and the name as the body', () => {
      api.createTeam('Payments').subscribe();

      const request = http.expectOne(teamsUrl);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ name: 'Payments' });
      request.flush(team);
    });

    it('renames a team with PUT to its own URL', () => {
      api.renameTeam(team.id, 'Mobile').subscribe();

      const request = http.expectOne(`${teamsUrl}/${team.id}`);

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ name: 'Mobile' });
      request.flush(team);
    });

    it('deletes a team with DELETE to its own URL', () => {
      api.deleteTeam(team.id).subscribe();

      const request = http.expectOne(`${teamsUrl}/${team.id}`);

      expect(request.request.method).toBe('DELETE');
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('sets the team members with PUT and the member ids', () => {
      api.setTeamMembers(team.id, [member.id]).subscribe();

      const request = http.expectOne(`${teamsUrl}/${team.id}/members`);

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ memberIds: [member.id] });
      request.flush(team);
    });
  });

  describe('skill aliases', () => {
    const groupsUrl = '/api/resource-pool/skill-alias-groups';
    const groupId = '22222222-2222-2222-2222-222222222222';
    const group: SkillAliasGroup = {
      id: groupId,
      canonicalName: '.NET',
      aliases: ['C#', 'ASP.NET Core'],
      status: 'Suggested',
    };
    const groupRequest = { canonicalName: '.NET', aliases: ['C#', 'ASP.NET Core'] };

    it('reads the pool skills with GET /api/resource-pool/skills', () => {
      let received: unknown = null;
      api.getPoolSkills().subscribe((response) => {
        received = response;
      });

      const request = http.expectOne('/api/resource-pool/skills');
      request.flush({ skills: [] });

      expect(request.request.method).toBe('GET');
      expect(received).toEqual({ skills: [] });
    });

    it('lists the alias groups with GET', () => {
      api.listAliasGroups().subscribe();

      const request = http.expectOne(groupsUrl);

      expect(request.request.method).toBe('GET');
      request.flush([group]);
    });

    it('creates a group with POST and the request as the body', () => {
      api.createAliasGroup(groupRequest).subscribe();

      const request = http.expectOne(groupsUrl);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual(groupRequest);
      request.flush({ ...group, status: 'Confirmed' });
    });

    it('updates a group with PUT to its own URL', () => {
      api.updateAliasGroup(groupId, groupRequest).subscribe();

      const request = http.expectOne(`${groupsUrl}/${groupId}`);

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual(groupRequest);
      request.flush(group);
    });

    it('deletes a group with DELETE to its own URL', () => {
      api.deleteAliasGroup(groupId).subscribe();

      const request = http.expectOne(`${groupsUrl}/${groupId}`);

      expect(request.request.method).toBe('DELETE');
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('confirms a suggestion with a POST to its confirm URL and no body', () => {
      api.confirmAliasGroup(groupId).subscribe();

      const request = http.expectOne(`${groupsUrl}/${groupId}/confirm`);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull();
      request.flush({ ...group, status: 'Confirmed' });
    });

    it('rejects a suggestion with a POST to its reject URL and no body', () => {
      api.rejectAliasGroup(groupId).subscribe();

      const request = http.expectOne(`${groupsUrl}/${groupId}/reject`);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull();
      request.flush({ ...group, status: 'Rejected' });
    });

    it('asks for suggestions with a POST to the suggestions URL and no body', () => {
      api.suggestAliases().subscribe();

      const request = http.expectOne(`${groupsUrl}/suggestions`);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull();
      request.flush({ createdGroups: [], consideredSkillCount: 0, discardedGroupCount: 0 });
    });
  });
});
