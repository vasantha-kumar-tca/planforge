import { blueprintViewOf, type BlueprintViewInput } from './blueprint-view';
import { planningRun } from './testing/planning.testing';

function input(overrides: Partial<BlueprintViewInput> = {}): BlueprintViewInput {
  return {
    run: planningRun({ status: 'AwaitingBlueprintReview', stage: 'DesigningBlueprint' }),
    runLoadFailed: false,
    blueprintLoadFailed: false,
    hasBlueprint: true,
    ...overrides,
  };
}

describe('blueprintViewOf', () => {
  it('loads while there is no run, and fails when the run could not be loaded', () => {
    expect(blueprintViewOf(input({ run: null }))).toBe('loading');
    expect(blueprintViewOf(input({ run: null, runLoadFailed: true }))).toBe('failed');
  });

  it('waits for a run that has no blueprint yet', () => {
    expect(blueprintViewOf(input({ run: planningRun({ stage: 'Analysing' }) }))).toBe('loading');
  });

  it('shows the run while it builds the plan after approval', () => {
    const run = planningRun({ status: 'Running', stage: 'DecomposingTasks' });
    expect(blueprintViewOf(input({ run }))).toBe('run');
  });

  it('keeps the blueprint while the decision is applied', () => {
    const run = planningRun({ status: 'Running', stage: 'ApplyingDecision' });
    expect(blueprintViewOf(input({ run }))).toBe('blueprint');
  });

  it('fails when the blueprint could not be loaded, and loads until it arrives', () => {
    expect(blueprintViewOf(input({ blueprintLoadFailed: true }))).toBe('failed');
    expect(blueprintViewOf(input({ hasBlueprint: false }))).toBe('loading');
  });
});
