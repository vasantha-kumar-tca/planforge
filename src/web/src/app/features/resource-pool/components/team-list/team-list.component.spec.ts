import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { setViewport } from '../../../../shared/ui/testing/viewport.testing';
import { type Team } from '../../data-access/models/team.model';
import { TeamListComponent } from './team-list.component';

const mobile: Team = { id: 't-mob', name: 'Mobile', memberCount: 1 };
const payments: Team = { id: 't-pay', name: 'Payments', memberCount: 3 };

describe('TeamListComponent', () => {
  let fixture: ComponentFixture<TeamListComponent>;
  let managed: string[];
  let renamed: string[];
  let deleted: string[];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  async function render(teams: Team[]): Promise<void> {
    fixture = TestBed.createComponent(TeamListComponent);
    managed = [];
    renamed = [];
    deleted = [];
    fixture.componentInstance.manageMembers.subscribe((id) => managed.push(id));
    fixture.componentInstance.rename.subscribe((id) => renamed.push(id));
    fixture.componentInstance.delete.subscribe((id) => deleted.push(id));
    fixture.componentRef.setInput('teams', teams);
    await fixture.whenStable();
  }

  function membersButton(name: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.getAttribute('aria-label') === `Members, ${name}`,
    );
    if (found === undefined) {
      throw new Error(`No Members button for ${name}`);
    }
    return found;
  }

  async function pickFromMenu(teamName: string, item: string): Promise<void> {
    root()
      .querySelector<HTMLButtonElement>(`button[aria-label="More actions for ${teamName}"]`)
      ?.click();
    await fixture.whenStable();
    Array.from(root().querySelectorAll<HTMLElement>('[role="menuitem"]'))
      .find((candidate) => candidate.textContent.trim() === item)
      ?.click();
    await fixture.whenStable();
  }

  describe('below 600px', () => {
    it('lists one card per team, in the order given, with its member count', async () => {
      await render([mobile, payments]);

      const items = Array.from(root().querySelectorAll('li.team'));

      expect(items.map((item) => item.querySelector('h3')?.textContent)).toEqual([
        'Mobile',
        'Payments',
      ]);
      expect(items.map((item) => item.querySelector('.count')?.textContent)).toEqual([
        '1 member',
        '3 members',
      ]);
    });

    it('asks for Members, Rename and Delete by team id', async () => {
      await render([mobile, payments]);

      membersButton('Payments').click();
      await pickFromMenu('Mobile', 'Rename');
      await pickFromMenu('Payments', 'Delete');

      expect(managed).toEqual(['t-pay']);
      expect(renamed).toEqual(['t-mob']);
      expect(deleted).toEqual(['t-pay']);
    });

    it('moves focus to the Members button or the menu trigger of a team', async () => {
      await render([mobile, payments]);

      fixture.componentInstance.focusAction('t-pay', 'members');
      expect(document.activeElement).toBe(membersButton('Payments'));

      fixture.componentInstance.focusAction('t-mob', 'menu');
      expect(document.activeElement?.getAttribute('aria-label')).toBe('More actions for Mobile');
    });
  });

  describe('at 600px and wider', () => {
    beforeEach(() => {
      setViewport('wide');
    });

    afterEach(() => {
      setViewport('narrow');
    });

    it('renders a captioned table with Name and Members columns', async () => {
      await render([mobile, payments]);

      expect(root().querySelector('ul.teams')).toBeNull();
      expect(root().querySelector('caption')?.textContent.trim()).toBe(
        'Teams with their number of members',
      );
      expect(
        Array.from(root().querySelectorAll('thead th')).map((cell) => cell.textContent.trim()),
      ).toEqual(['Name', 'Members', 'Actions']);
      expect(
        Array.from(root().querySelectorAll('tbody tr')).map((row) =>
          Array.from(row.querySelectorAll('th, td'))
            .slice(0, 2)
            .map((cell) => cell.textContent.trim()),
        ),
      ).toEqual([
        ['Mobile', '1'],
        ['Payments', '3'],
      ]);
    });

    it('does not give a row its own stacking context, so an open menu stays above the next row', async () => {
      await render([mobile, payments]);

      for (const actions of Array.from(root().querySelectorAll('.row-actions'))) {
        const style = getComputedStyle(actions);

        expect(style.zIndex).toBe('auto');
        expect(style.position).toBe('static');
      }
    });

    it('names the Members button with the team, without a stray space', async () => {
      await render([payments]);

      const button = membersButton('Payments');

      expect(button.getAttribute('aria-label')).toBe('Members, Payments');
      expect(button.textContent.trim()).toBe('Members');
    });
  });
});
