import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { type TeamMemberRules } from '../../data-access/models/team-member-rules.model';
import { ResourcePoolApiService } from '../../data-access/resource-pool-api.service';
import { ResourcePoolStore } from '../../data-access/resource-pool.store';
import { ResourcePoolPageComponent } from './resource-pool-page.component';

const rules: TeamMemberRules = {
  defaultWeeklyCapacityHours: 40,
  maximumWeeklyCapacityHours: 60,
  maximumWeeklyCapacityDecimalPlaces: 2,
  minimumProficiency: 1,
  maximumProficiency: 5,
};

function member(id: string, name: string): TeamMember {
  return { id, name, weeklyCapacityHours: 40, skills: [{ name: 'C#', proficiency: 4 }] };
}

const zoe = member('id-zoe', 'Zoe');
const adam = member('id-adam', 'Adam');

describe('ResourcePoolPageComponent', () => {
  const api = {
    listMembers: vi.fn<ResourcePoolApiService['listMembers']>(),
    getRules: vi.fn<ResourcePoolApiService['getRules']>(),
    addMember: vi.fn<ResourcePoolApiService['addMember']>(),
    updateMember: vi.fn<ResourcePoolApiService['updateMember']>(),
    deleteMember: vi.fn<ResourcePoolApiService['deleteMember']>(),
  };
  let fixture: ComponentFixture<ResourcePoolPageComponent>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function names(): string[] {
    return Array.from(root().querySelectorAll('.members .member > .name')).map((name) =>
      name.textContent.trim(),
    );
  }

  function rowButton(action: 'edit' | 'delete', id: string): HTMLButtonElement {
    return requireElement(
      root(),
      `button[data-action="${action}"][data-member-id="${id}"]`,
      HTMLButtonElement,
    );
  }

  function dialogButton(label: string): HTMLButtonElement {
    const buttons = Array.from(root().querySelectorAll('rm-confirm-dialog footer button'));
    const match = buttons.find((button) => button.textContent.trim() === label);
    if (!(match instanceof HTMLButtonElement)) {
      throw new Error(`No "${label}" button in the confirm dialog.`);
    }
    return match;
  }

  async function openPage(...members: TeamMember[]): Promise<void> {
    api.listMembers.mockReturnValue(of(members));
    api.getRules.mockReturnValue(of(rules));
    fixture = TestBed.createComponent(ResourcePoolPageComponent);
    await fixture.whenStable();
  }

  async function click(button: HTMLElement): Promise<void> {
    button.click();
    await fixture.whenStable();
  }

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [ResourcePoolStore, { provide: ResourcePoolApiService, useValue: api }],
    });
  });

  it('shows the empty state with an add button when the pool is empty', async () => {
    await openPage();

    expect(root().textContent).toContain('No team members yet');
    expect(root().querySelector('.members')).toBeNull();
  });

  it('lists the members in the order the API sends them', async () => {
    await openPage(zoe, adam);

    expect(names()).toEqual(['Zoe', 'Adam']);
  });

  describe('deleting a member (AC 7)', () => {
    it('asks for confirmation first, without deleting', async () => {
      await openPage(zoe, adam);

      await click(rowButton('delete', zoe.id));

      expect(root().textContent).toContain('Delete Zoe?');
      expect(api.deleteMember).not.toHaveBeenCalled();
      expect(names()).toEqual(['Zoe', 'Adam']);
    });

    it('keeps the member and returns focus to the Delete button on Cancel', async () => {
      await openPage(zoe, adam);
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Cancel'));

      expect(api.deleteMember).not.toHaveBeenCalled();
      expect(names()).toEqual(['Zoe', 'Adam']);
      expect(document.activeElement).toBe(rowButton('delete', zoe.id));
    });

    it('calls DELETE on confirm and the row disappears', async () => {
      await openPage(zoe, adam);
      api.deleteMember.mockReturnValue(of(null));
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(api.deleteMember).toHaveBeenCalledWith(zoe.id);
      expect(names()).toEqual(['Adam']);
    });

    it('moves focus to the Edit button of the next row after a delete', async () => {
      await openPage(zoe, adam);
      api.deleteMember.mockReturnValue(of(null));
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(document.activeElement).toBe(rowButton('edit', adam.id));
    });

    it('shows the busy label on the confirm button while the request runs', async () => {
      await openPage(zoe);
      const pending = new Subject<null>();
      api.deleteMember.mockReturnValue(pending);
      await click(rowButton('delete', zoe.id));

      await click(dialogButton('Delete'));

      expect(root().querySelector('rm-confirm-dialog footer')?.textContent).toContain('Deleting');
      pending.next(null);
      pending.complete();
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(root().textContent).toContain('No team members yet');
      });
    });
  });

  describe('editing a member', () => {
    it('opens the form filled with the member', async () => {
      await openPage(zoe);

      await click(rowButton('edit', zoe.id));

      const name = requireElement(root(), 'rm-team-member-form input', HTMLInputElement);
      expect(name.value).toBe('Zoe');
    });
  });
});
