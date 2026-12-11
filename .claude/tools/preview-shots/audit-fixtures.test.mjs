import assert from 'node:assert/strict';
import test from 'node:test';
import { auditRoutes, fixtureFor, projectId, scenarioFor } from './audit-fixtures.mjs';

const json = (method, pathname, scenario) => JSON.parse(fixtureFor(method, pathname, scenario).body);
const runPath = `/api/projects/${projectId}/planning-runs/latest`;

test('the teams list has a team with members and an empty team', () => {
  const teams = json('GET', '/api/resource-pool/teams');
  assert.ok(teams.some((team) => team.memberCount > 0));
  assert.ok(teams.some((team) => team.memberCount === 0));
});

test('members carry teamId and teamName, some of them null', () => {
  const members = json('GET', '/api/resource-pool/members');
  assert.ok(members.every((member) => 'teamId' in member && 'teamName' in member));
  assert.ok(members.some((member) => member.teamId !== null));
  assert.ok(members.some((member) => member.teamId === null && member.teamName === null));
});

test('team member counts match the members that name the team', () => {
  const members = json('GET', '/api/resource-pool/members');
  for (const team of json('GET', '/api/resource-pool/teams')) {
    assert.equal(members.filter((member) => member.teamId === team.id).length, team.memberCount);
  }
});

test('runs and plan versions carry a scope', () => {
  const run = json('GET', runPath, { run: 'review', stage: 'DesigningBlueprint' });
  assert.equal(run.scope.mode, 'Teams');
  assert.ok(run.scope.teamNames.length > 0);
  assert.deepEqual(json('GET', `/api/projects/${projectId}/plan-versions/latest`).scope, run.scope);
  assert.deepEqual(json('GET', `/api/projects/${projectId}/plan-versions`).versions[0].scope, run.scope);
});

test('the none scenario has no run yet', () => {
  assert.equal(fixtureFor('GET', runPath, { run: 'none', stage: 'DesigningBlueprint' }).status, 404);
});

test('every dialog route opens its dialog through actions and keeps its own run state', () => {
  const dialogRoutes = auditRoutes.filter((route) => /#(planning-scope|new-team|rename-team|team-members|member-form)/.test(route.path));
  assert.equal(dialogRoutes.length, 7);
  for (const route of dialogRoutes) assert.ok(route.actions.length > 0, route.path);
  assert.equal(scenarioFor(auditRoutes.find((route) => route.path.endsWith('#planning-scope')), false).run, 'none');
});
