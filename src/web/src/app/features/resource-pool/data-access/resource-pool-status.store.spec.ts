import { ResourcePoolStatusStore } from './resource-pool-status.store';

describe('ResourcePoolStatusStore', () => {
  it('starts empty, shows the latest message and can be cleared', () => {
    const status = new ResourcePoolStatusStore();

    expect(status.message()).toBeNull();

    status.show('Added Mei Lin to the resource pool.');
    status.show('Confirmed the alias group .NET. Skill counts are updated.');

    expect(status.message()).toBe('Confirmed the alias group .NET. Skill counts are updated.');

    status.clear();

    expect(status.message()).toBeNull();
  });
});
