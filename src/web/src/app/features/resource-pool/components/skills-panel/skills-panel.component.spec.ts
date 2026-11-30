import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { setScrollSize } from '../../../../shared/ui/testing/resize-observer.testing';
import { type PoolSkill } from '../../models/skill-alias.model';
import { SkillsPanelComponent } from './skills-panel.component';

const dotNet: PoolSkill = {
  name: '.NET',
  holderCount: 3,
  aliasGroupId: 'group-1',
  aliases: ['C#', 'ASP.NET Core'],
};
const angular: PoolSkill = { name: 'Angular', holderCount: 1, aliasGroupId: null, aliases: [] };
const azure: PoolSkill = { name: 'Azure', holderCount: 0, aliasGroupId: null, aliases: [] };

describe('SkillsPanelComponent', () => {
  let fixture: ComponentFixture<SkillsPanelComponent>;
  let editRequests: string[];
  let deleteRequests: string[];

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function rows(): HTMLElement[] {
    return Array.from(root().querySelectorAll<HTMLElement>('li.skill'));
  }

  function text(element: Element | null | undefined): string {
    return (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function buttonNamed(name: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.getAttribute('aria-label') === name,
    );
    if (found === undefined) {
      throw new Error(`No button named "${name}"`);
    }
    return found;
  }

  async function render(skills: PoolSkill[]): Promise<void> {
    fixture = TestBed.createComponent(SkillsPanelComponent);
    editRequests = [];
    deleteRequests = [];
    fixture.componentInstance.editGroupRequested.subscribe((id) => editRequests.push(id));
    fixture.componentInstance.deleteGroupRequested.subscribe((id) => deleteRequests.push(id));
    fixture.componentRef.setInput('skills', skills);
    await fixture.whenStable();
  }

  it('renders one row per skill, in the order given, without sorting', async () => {
    await render([azure, dotNet, angular]);

    expect(rows().map((row) => text(row.querySelector('.name')))).toEqual([
      'Azure',
      '.NET',
      'Angular',
    ]);
  });

  it('shows a group as one row with its total and its aliases listed by name', async () => {
    await render([dotNet]);

    const [row] = rows();

    expect(text(row.querySelector('.name'))).toBe('.NET');
    expect(text(row.querySelector('.holders'))).toBe('3 holders');
    expect(text(row.querySelector('.aliases'))).toBe('Alias group. Also counts: C#, ASP.NET Core');
  });

  it('shows no count per alias, only the one total', async () => {
    await render([dotNet]);

    expect(root().querySelectorAll('.holders')).toHaveLength(1);
  });

  it('shows an ungrouped skill as name and holders only, with no actions', async () => {
    await render([angular]);

    const [row] = rows();

    expect(text(row.querySelector('.holders'))).toBe('1 holder');
    expect(row.querySelector('.aliases')).toBeNull();
    expect(row.querySelector('button')).toBeNull();
  });

  it.each([
    [0, '0 holders'],
    [1, '1 holder'],
    [2, '2 holders'],
  ])('writes %i holders with its unit', async (count, label) => {
    await render([{ ...angular, holderCount: count }]);

    expect(text(root().querySelector('.holders'))).toBe(label);
  });

  it('renders names exactly as given, without trimming or changing case', async () => {
    await render([{ ...angular, name: ' c# ' }]);

    expect(root().querySelector('.name')?.textContent).toBe(' c# ');
  });

  it('labels the list by the "Skills in the pool" h2 and keeps the record names out of headings', async () => {
    await render([dotNet, angular]);

    const heading = root().querySelector('h2');
    const list = root().querySelector('ul');

    expect(heading?.textContent.trim()).toBe('Skills in the pool');
    expect(heading?.getAttribute('tabindex')).toBe('-1');
    expect(list?.getAttribute('role')).toBe('list');
    expect(list?.getAttribute('aria-labelledby')).toBe(heading?.id);
    expect(root().querySelectorAll('h3')).toHaveLength(0);
  });

  it('explains what a holder is', async () => {
    await render([angular]);

    expect(text(root().querySelector('.explanation'))).toBe(
      'Holders count every team member with the skill, at any proficiency. A confirmed alias group is counted once, with all its aliases.',
    );
  });

  it('shows the empty state when there are no skills', async () => {
    await render([]);

    expect(root().textContent).toContain('No skills yet');
    expect(root().textContent).toContain('Skills appear here when team members have them.');
    expect(root().querySelector('ul')).toBeNull();
  });

  describe('group actions', () => {
    it('gives a group row Edit and Delete with names that start with their visible text', async () => {
      await render([dotNet]);

      expect(buttonNamed('Edit alias group .NET').textContent.trim()).toBe('Edit');
      expect(buttonNamed('Delete alias group .NET').textContent.trim()).toBe('Delete');
    });

    it('asks to edit a group by its id', async () => {
      await render([angular, dotNet]);

      buttonNamed('Edit alias group .NET').click();

      expect(editRequests).toEqual(['group-1']);
      expect(deleteRequests).toEqual([]);
    });

    it('asks to delete a group by its id', async () => {
      await render([dotNet]);

      buttonNamed('Delete alias group .NET').click();

      expect(deleteRequests).toEqual(['group-1']);
    });

    it('puts Edit before Delete in the tab order', async () => {
      await render([dotNet]);

      const order = Array.from(root().querySelectorAll('button')).map((button) =>
        button.getAttribute('aria-label'),
      );

      expect(order).toEqual(['Edit alias group .NET', 'Delete alias group .NET']);
    });
  });

  describe('focus', () => {
    it('focuses the Edit or Delete of the group with that id and says so', async () => {
      await render([dotNet]);

      expect(fixture.componentInstance.focusRowAction('group-1', 'delete')).toBe(true);
      expect(document.activeElement).toBe(buttonNamed('Delete alias group .NET'));

      expect(fixture.componentInstance.focusRowAction('group-1', 'edit')).toBe(true);
      expect(document.activeElement).toBe(buttonNamed('Edit alias group .NET'));
    });

    it('reports false and leaves focus alone for a group that is not listed', async () => {
      await render([dotNet]);
      const before = document.activeElement;

      expect(fixture.componentInstance.focusRowAction('missing', 'edit')).toBe(false);
      expect(document.activeElement).toBe(before);
    });

    it('focuses the heading', async () => {
      await render([dotNet]);

      fixture.componentInstance.focusHeading();

      expect(document.activeElement).toBe(root().querySelector('h2'));
    });
  });

  describe('revealRow', () => {
    it('scrolls the row of a group into view without moving focus', async () => {
      await render([azure, dotNet]);
      const row = rows().find((candidate) => text(candidate.querySelector('.name')) === '.NET');
      const scrollIntoView = vi.fn();
      if (row === undefined) {
        throw new Error('No .NET row');
      }
      row.scrollIntoView = scrollIntoView;
      setScrollSize(requireElement(root(), '.body', HTMLElement), 600, 200);
      const before = document.activeElement;

      expect(fixture.componentInstance.revealRow('group-1')).toBe(true);

      expect(scrollIntoView).toHaveBeenCalledWith({ block: 'nearest' });
      expect(document.activeElement).toBe(before);
    });

    it('reports false for a group that is not listed', async () => {
      await render([dotNet]);

      expect(fixture.componentInstance.revealRow('missing')).toBe(false);
    });
  });

  it('puts the empty state one level under the panel heading', async () => {
    await render([]);

    expect(text(root().querySelector('rm-empty-state h3'))).toBe('No skills yet');
    expect(root().querySelector('.body')?.hasAttribute('tabindex')).toBe(false);
  });
});
