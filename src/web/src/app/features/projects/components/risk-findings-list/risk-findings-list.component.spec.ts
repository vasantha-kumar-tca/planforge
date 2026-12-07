import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type PlanRisks } from '../../models/risk.model';
import { MEMBER_ANNA, MEMBER_BEN } from '../../testing/plan-hierarchy.testing';
import { noRisks, notRequestedRisks, readyRisks } from '../../testing/risk.testing';
import { RiskFindingsListComponent } from './risk-findings-list.component';

describe('RiskFindingsListComponent', () => {
  async function render(
    risks: PlanRisks,
    inputs: Record<string, unknown> = {},
  ): Promise<ComponentFixture<RiskFindingsListComponent>> {
    const fixture = TestBed.createComponent(RiskFindingsListComponent);
    fixture.componentRef.setInput('risks', risks);
    fixture.componentRef.setInput('viewState', 'ready');
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(fixture: ComponentFixture<unknown>): string {
    return root(fixture).textContent;
  }

  function button(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement {
    const found = Array.from(root(fixture).querySelectorAll('button')).find((candidate) =>
      candidate.textContent.includes(label),
    );
    if (found === undefined) {
      throw new Error(`No button "${label}".`);
    }
    return found;
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the four groups with a heading and an icon each', async () => {
    const fixture = await render(readyRisks());

    const headings = Array.from(root(fixture).querySelectorAll('h4')).map((h) =>
      h.textContent.trim(),
    );

    expect(headings).toEqual([
      'Unassignable tasks',
      'Overloaded people',
      'Bus factor',
      'Bottlenecks',
    ]);
    expect(root(fixture).querySelectorAll('h4 rm-icon')).toHaveLength(4);
    expect(text(fixture)).toContain('Gaps and risks (5)');
  });

  it('words an unassignable task with its skill, reason and the server recommendation', async () => {
    const fixture = await render(readyRisks());

    const content = text(fixture);

    expect(content).toContain('T3 Design the dashboard');
    expect(content).toContain('Angular, level 4');
    expect(content).toContain('No qualified person in the pool');
    expect(content).toContain('Hire');
    expect(content).toContain('No one has Angular 4.');
  });

  it('says "No recommendation yet" when the server gave none', async () => {
    const risks = notRequestedRisks();
    const fixture = await render(risks, { viewState: 'loading' });

    expect(text(fixture)).toContain('No recommendation yet');
    expect(text(fixture)).toContain('Explanation coming…');
  });

  it('shows the pin reason and what to change, with no recommendation, for a pin-caused task', async () => {
    const fixture = await render(readyRisks());

    const content = text(fixture);

    expect(content).toContain('The pinned person is not qualified');
    expect(content).toContain('Change the pin to assign it.');
  });

  it('names the person an Upskill points at, with what they have', async () => {
    const risks = notRequestedRisks();
    const fixture = await render({
      ...risks,
      unassignable: [
        {
          ...risks.unassignable[0],
          recommendation: 'Upskill',
          nearestMember: {
            memberId: MEMBER_BEN,
            memberName: 'Ben Cole',
            currentProficiency: 2,
            freeHours: 64,
          },
        },
      ],
    });

    expect(text(fixture)).toContain('Upskill');
    expect(text(fixture)).toContain('has Angular 2 and 64 h free');
    expect(button(fixture, 'Ben Cole')).toBeDefined();
  });

  it('shows the hours and the percentage of an overloaded person, and the percentage is left out when null', async () => {
    const risks = notRequestedRisks();
    const withPercent = await render(risks);
    const without = await render({
      ...risks,
      overloaded: [{ ...risks.overloaded[0], utilisationPercent: null }],
    });

    expect(text(withPercent)).toContain('250 of 256 h · 97.7 %');
    expect(text(withPercent)).toContain('Overloaded');
    expect(text(without)).toContain('250 of 256 h');
    expect(text(without)).not.toContain('%');
  });

  it('shows the bus factor with the person and one button per task', async () => {
    const fixture = await render(notRequestedRisks());

    expect(text(fixture)).toContain('React: only');
    expect(button(fixture, 'T1 Set up the database')).toBeDefined();
    expect(button(fixture, 'T2 Build the API')).toBeDefined();
  });

  it('shows a bottleneck with how many tasks it blocks and why', async () => {
    const fixture = await render(notRequestedRisks());

    expect(text(fixture)).toContain('Blocks 3 tasks');
    expect(text(fixture)).toContain('Only');
    expect(text(fixture)).toContain('can do it');
  });

  it('words an overloaded-assignee bottleneck in the plural for two people', async () => {
    const risks = notRequestedRisks();
    const fixture = await render({
      ...risks,
      bottlenecks: [
        {
          ...risks.bottlenecks[0],
          cause: 'OverloadedAssignee',
          members: [
            { memberId: MEMBER_ANNA, memberName: 'Anna Berg' },
            { memberId: MEMBER_BEN, memberName: 'Ben Cole' },
          ],
        },
      ],
    });

    expect(text(fixture)).toContain('are overloaded');
  });

  it('shows a removed person as text, not a button', async () => {
    const risks = notRequestedRisks();
    const fixture = await render({
      ...risks,
      overloaded: [{ ...risks.overloaded[0], memberName: null }],
    });

    expect(text(fixture)).toContain('Former member');
    expect(
      Array.from(root(fixture).querySelectorAll('button')).some((b) =>
        b.textContent.includes('Former member'),
      ),
    ).toBe(false);
  });

  it('marks each group heading and the overloaded rows with an icon', async () => {
    const fixture = await render(notRequestedRisks());

    expect(root(fixture).querySelectorAll('.group-heading rm-icon')).toHaveLength(4);
    expect(root(fixture).querySelector('.overloaded-label rm-icon')).not.toBeNull();
  });

  it('is busy while explanations load or a new version is read, and not otherwise', async () => {
    const loading = await render(notRequestedRisks(), { viewState: 'loading' });
    const reloading = await render(notRequestedRisks(), { reloading: true });
    const idle = await render(notRequestedRisks());
    const busyOf = (fixture: ComponentFixture<unknown>): string | null | undefined =>
      root(fixture).querySelector('section')?.getAttribute('aria-busy');

    expect(busyOf(loading)).toBe('true');
    expect(busyOf(reloading)).toBe('true');
    expect(busyOf(idle)).toBe('false');
  });

  it('marks the unavailable notice with a warning icon', async () => {
    const fixture = await render(notRequestedRisks(), {
      viewState: 'unavailable',
      unavailableReason: 'Failed',
    });

    expect(root(fixture).querySelector('.unavailable rm-icon')).not.toBeNull();
  });

  it('asks for a task and for a member when their buttons are pressed', async () => {
    const fixture = await render(notRequestedRisks());
    const tasks: string[] = [];
    const members: string[] = [];
    fixture.componentInstance.taskRequested.subscribe((id) => tasks.push(id));
    fixture.componentInstance.memberRequested.subscribe((id) => members.push(id));

    button(fixture, 'T3 Design the dashboard').click();
    button(fixture, 'Anna Berg').click();

    expect(tasks).toEqual(['T3']);
    expect(members).toEqual([MEMBER_ANNA]);
  });

  it('shows a clear empty state, with the policy threshold in words, when there are no findings', async () => {
    const fixture = await render(noRisks());

    expect(text(fixture)).toContain('No gaps or risks in this version.');
    expect(text(fixture)).toContain('95 %');
    expect(root(fixture).querySelectorAll('h4')).toHaveLength(1);
  });

  it('shows the findings with a notice and Try again when explanations are unavailable', async () => {
    const fixture = await render(notRequestedRisks(), {
      viewState: 'unavailable',
      unavailableReason: 'Failed',
    });
    let retries = 0;
    fixture.componentInstance.retryRequested.subscribe(() => (retries += 1));

    expect(text(fixture)).toContain(
      'Explanations unavailable. The findings are checked and complete.',
    );
    expect(text(fixture)).toContain('T3 Design the dashboard');
    button(fixture, 'Try again').click();

    expect(retries).toBe(1);
  });

  it('offers no Try again when no model is configured', async () => {
    const fixture = await render(notRequestedRisks(), {
      viewState: 'unavailable',
      unavailableReason: 'NotConfigured',
    });

    expect(text(fixture)).toContain('The AI model is not set up');
    expect(text(fixture)).not.toContain('Try again');
  });

  it('says the findings cover the whole plan when filters are on', async () => {
    const fixture = await render(notRequestedRisks(), { filtersOn: true });

    expect(text(fixture)).toContain('Covers the whole plan, not only the filtered tasks.');
  });

  it('expands and collapses through the disclosure', async () => {
    const fixture = await render(notRequestedRisks(), { expanded: false });
    const changes: boolean[] = [];
    fixture.componentInstance.expandedChange.subscribe((open) => changes.push(open));
    const disclosure = button(fixture, 'Gaps and risks (5)');

    expect(disclosure.getAttribute('aria-expanded')).toBe('false');
    expect(root(fixture).querySelector<HTMLElement>('.body')?.hidden).toBe(true);
    disclosure.click();

    expect(changes).toEqual([true]);
  });

  it('is one tappable row on a narrow screen', async () => {
    const fixture = await render(notRequestedRisks(), { layout: 'row' });
    let opened = 0;
    fixture.componentInstance.openRequested.subscribe(() => (opened += 1));

    button(fixture, 'Gaps and risks (5)').click();

    expect(opened).toBe(1);
    expect(root(fixture).querySelector('h4')).toBeNull();
  });

  it('shows its body in the sheet without a disclosure', async () => {
    const fixture = await render(notRequestedRisks(), { layout: 'sheet', expanded: false });

    expect(root(fixture).querySelector('h3')).toBeNull();
    expect(root(fixture).querySelector<HTMLElement>('.body')?.hidden).toBe(false);
  });
});
