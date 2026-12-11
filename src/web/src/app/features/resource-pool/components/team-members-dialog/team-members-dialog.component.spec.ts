import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type Team } from '../../data-access/models/team.model';
import { type TeamMember } from '../../data-access/models/team-member.model';
import { TeamMembersDialogComponent } from './team-members-dialog.component';

const payments: Team = { id: 't-pay', name: 'Payments', memberCount: 1 };

function member(id: string, name: string, team: Team | null = null): TeamMember {
  return {
    id,
    name,
    weeklyCapacityHours: 40,
    yearsOfExperience: null,
    teamId: team?.id ?? null,
    teamName: team?.name ?? null,
    skills: [{ name: 'C#', proficiency: 4, yearsOfExperience: null }],
  };
}

const mobile: Team = { id: 't-mob', name: 'Mobile', memberCount: 1 };

@Component({
  imports: [TeamMembersDialogComponent],
  template: `
    <rm-team-members-dialog
      [team]="payments"
      [members]="members()"
      [saving]="saving()"
      [formError]="formError()"
      [teamGone]="teamGone()"
      (save)="saves.set([...saves(), $event])"
      (cancelled)="cancellations.set(cancellations() + 1)"
    />
  `,
})
class Host {
  protected readonly payments = payments;
  readonly members = signal<readonly TeamMember[]>([]);
  readonly saving = signal(false);
  readonly formError = signal<string | null>(null);
  readonly teamGone = signal(false);
  readonly saves = signal<readonly (readonly string[])[]>([]);
  readonly cancellations = signal(0);
}

describe('TeamMembersDialogComponent', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function checkboxes(): HTMLInputElement[] {
    return Array.from(root().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'));
  }

  function labelOf(box: HTMLInputElement): string {
    return (
      root().querySelector(`label[for="${box.id}"]`)?.textContent.replace(/\s+/g, ' ').trim() ?? ''
    );
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}"`);
    }
    return found;
  }

  async function render(members: TeamMember[]): Promise<void> {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    host.members.set(members);
    await fixture.whenStable();
  }

  it('is titled "Members of Payments", with the move explanation and a labelled group', async () => {
    await render([member('a', 'Asha', payments)]);

    expect(root().querySelector('h2')?.textContent).toBe('Members of Payments');
    expect(root().querySelector('legend')?.textContent).toBe('Members of Payments');
    expect(root().querySelector('.intro')?.textContent).toContain(
      'A member can be in one team only',
    );
  });

  it('checks the team members, and shows where each other member is now', async () => {
    await render([member('a', 'Asha', payments), member('b', 'Ben'), member('c', 'Chi', mobile)]);

    expect(checkboxes().map((box) => box.checked)).toEqual([true, false, false]);
    expect(checkboxes().map(labelOf)).toEqual(['Asha', 'Ben No team', 'Chi In Mobile']);
  });

  it('saves exactly the checked members', async () => {
    await render([member('a', 'Asha', payments), member('b', 'Ben'), member('c', 'Chi', mobile)]);

    checkboxes()[0]?.click();
    checkboxes()[2]?.click();
    button('Save members').click();
    await fixture.whenStable();

    expect(host.saves()).toEqual([['c']]);
  });

  it('can save an empty team', async () => {
    await render([member('a', 'Asha', payments)]);

    checkboxes()[0]?.click();
    button('Save members').click();
    await fixture.whenStable();

    expect(host.saves()).toEqual([[]]);
  });

  it('says there are no members and offers only Close when the pool is empty', async () => {
    await render([]);

    expect(root().textContent).toContain('No members yet. Add members first.');
    expect(Array.from(root().querySelectorAll('button')).map((b) => b.textContent.trim())).toEqual([
      'Close',
    ]);
  });

  it('reports Cancel, and does not save while saving', async () => {
    await render([member('a', 'Asha')]);

    button('Cancel').click();
    host.saving.set(true);
    await fixture.whenStable();
    button('Saving…').click();

    expect(host.cancellations()).toBe(1);
    expect(host.saves()).toEqual([]);
  });

  it('shows a failed save message in the group', async () => {
    await render([member('a', 'Asha')]);

    host.formError.set('Could not save the team. Try again.');
    await fixture.whenStable();

    expect(root().querySelector('.error')?.textContent).toContain('Could not save the team.');
  });

  it('replaces the list with "This team no longer exists." and a focused Close', async () => {
    await render([member('a', 'Asha')]);

    host.teamGone.set(true);
    await fixture.whenStable();

    expect(root().querySelector('[role="alert"]')?.textContent).toBe('This team no longer exists.');
    expect(checkboxes()).toHaveLength(0);
    expect(document.activeElement).toBe(button('Close'));
  });
});
