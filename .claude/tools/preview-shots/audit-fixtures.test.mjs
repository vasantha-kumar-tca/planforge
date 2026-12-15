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
  const dialogRoutes = auditRoutes.filter((route) => /#(planning-scope|new-team|rename-team|team-members|member-form)(?!-tooltip)/.test(route.path));
  assert.equal(dialogRoutes.length, 7);
  for (const route of dialogRoutes) assert.ok(route.actions.length > 0, route.path);
  assert.equal(scenarioFor(auditRoutes.find((route) => route.path.endsWith('#planning-scope')), false).run, 'none');
});

test('tooltip routes open their overlay by hover as the last action', () => {
  const tooltipRoutes = auditRoutes.filter((route) => route.path.endsWith('-tooltip'));
  assert.deepEqual(
    tooltipRoutes.map((route) => route.path),
    ['/projects#duration-tooltip', '/resource-pool#member-form-tooltip', '/projects#row-action-tooltip'],
  );
  for (const route of tooltipRoutes) {
    assert.equal(route.actions.at(-1).hover, true, route.path);
    assert.equal(route.widths, undefined, `${route.path} runs at every width, 320 px included`);
  }
  assert.equal(tooltipRoutes[0].actions[0].name, 'Create project');
  assert.equal(tooltipRoutes[0].actions[1].name, 'Increase duration (weeks)');
  assert.equal(tooltipRoutes[1].actions[0].name, 'Add team member');
  assert.equal(tooltipRoutes[1].actions[1].name, 'Increase weekly capacity (hours)');
});

test('the row action tooltip names the delete button of the fixture project', () => {
  const route = auditRoutes.find((candidate) => candidate.path === '/projects#row-action-tooltip');
  const [project] = json('GET', '/api/projects');
  assert.equal(route.actions[0].name, `Delete project ${project.name}`);
});
