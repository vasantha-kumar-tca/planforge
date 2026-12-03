import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../../core/toast/toast.service';
import { ResourcePoolStatusStore } from './resource-pool-status.store';

describe('ResourcePoolStatusStore', () => {
  it('starts empty, shows the latest message and can be cleared', () => {
    const status = TestBed.runInInjectionContext(() => new ResourcePoolStatusStore());

    expect(status.message()).toBeNull();

    status.show('Added Mei Lin to the resource pool.');
    status.show('Confirmed the alias group .NET. Skill counts are updated.');

    expect(status.message()).toBe('Confirmed the alias group .NET. Skill counts are updated.');

    status.clear();

    expect(status.message()).toBeNull();
  });

  it('floats each outcome as a toast', () => {
    const toast = TestBed.inject(ToastService);
    const status = TestBed.runInInjectionContext(() => new ResourcePoolStatusStore());

    status.show('Added Mei Lin to the resource pool.');

    expect(toast.toast()?.text).toBe('Added Mei Lin to the resource pool.');
  });
});
