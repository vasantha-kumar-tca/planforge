import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { type TeamMember, type UpdateTeamMemberRequest } from './models/team-member.model';
import { ResourcePoolApiService } from './resource-pool-api.service';

const member: TeamMember = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Mei Lin',
  weeklyCapacityHours: 32,
  skills: [{ name: 'Python', proficiency: 5 }],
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
    const body = { name: 'Mei Lin', weeklyCapacityHours: 37.25, skills: member.skills };
    api.addMember(body).subscribe();

    const request = http.expectOne('/api/resource-pool/members');

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush(member);
  });

  it('adds a member without hours when the request leaves them out', () => {
    api.addMember({ name: 'Mei Lin', skills: member.skills }).subscribe();

    const request = http.expectOne('/api/resource-pool/members');

    expect(request.request.body).toEqual({ name: 'Mei Lin', skills: member.skills });
    request.flush(member);
  });

  it('updates a member with PUT to its own URL', () => {
    const body: UpdateTeamMemberRequest = {
      name: 'Mei Lin',
      weeklyCapacityHours: 30,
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
});
