import { type ArchitectureView, type DiagramNode } from '../../models/planning.model';
import { techChoice } from '../../testing/planning.testing';
import { toolingItemsOf } from './architecture-tooling.model';

function tool(
  id: string,
  layer: string,
  order: number,
  deliveryGroup?: DiagramNode['deliveryGroup'],
): DiagramNode {
  return {
    id,
    type: 'Container',
    name: layer,
    description: '',
    band: 'Delivery',
    order,
    layer,
    containerKind: 'Other',
    deliveryGroup,
    evidence: [],
  };
}

const runtime: DiagramNode = { ...tool('C1', 'Frontend', 0), band: 'Front' };

const view: ArchitectureView = {
  legacy: false,
  relationships: [],
  nodes: [
    runtime,
    tool('C3', 'Testing', 1, 'Testing'),
    tool('C2', 'CI/CD', 0, 'SourceAndCiCd'),
    tool('C4', 'Old tool', 2),
  ],
};

const choices = [
  techChoice({ layer: 'Frontend', technology: 'Angular' }),
  techChoice({
    layer: 'CI/CD',
    technology: 'GitHub Actions',
    origin: 'Preferred',
    potentialGap: true,
  }),
  techChoice({ layer: 'Testing', technology: 'xUnit', origin: 'PoolAligned' }),
  techChoice({ layer: 'Old tool', technology: 'Make', origin: 'Recommended' }),
];

describe('toolingItemsOf', () => {
  it('lists only delivery nodes in their order, with the group the server gave them', () => {
    const items = toolingItemsOf(view, choices, []);

    expect(items.map((item) => [item.id, item.technology, item.group])).toEqual([
      ['CI/CD', 'GitHub Actions', 'SourceAndCiCd'],
      ['Testing', 'xUnit', 'Testing'],
      ['Old tool', 'Make', 'OtherTooling'],
    ]);
    expect(items[0].potentialGap).toBe(true);
    expect(items[0].origin).toBe('Preferred');
  });

  it('shows a pending swap as the new technology, without origin or gap', () => {
    const items = toolingItemsOf(view, choices, [
      {
        layer: 'CI/CD',
        technology: 'GitLab CI',
        skillName: 'GitLab',
        mandatedSwapConfirmed: false,
      },
    ]);

    expect(items[0]).toMatchObject({ technology: 'GitLab CI', origin: null, potentialGap: false });
  });

  it('leaves out a node whose layer has no choice', () => {
    const items = toolingItemsOf(view, choices.slice(0, 2), []);

    expect(items.map((item) => item.id)).toEqual(['CI/CD']);
  });
});
