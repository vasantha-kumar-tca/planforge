import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type PlanChartId } from '../../models/plan.model';
import { planHierarchy } from '../../testing/plan-hierarchy.testing';
import { PlanChartsComponent, type TableViewChange } from './plan-charts.component';

describe('PlanChartsComponent', () => {
  let fixture: ComponentFixture<PlanChartsComponent>;
  let root: HTMLElement;
  let changes: TableViewChange[];

  async function render(
    overrides: { peopleLoad?: [] } = {},
    tableViews: ReadonlySet<PlanChartId> = new Set(),
  ): Promise<void> {
    fixture = TestBed.createComponent(PlanChartsComponent);
    fixture.componentRef.setInput('charts', { ...planHierarchy().charts, ...overrides });
    fixture.componentRef.setInput('tableViews', tableViews);
    changes = [];
    fixture.componentInstance.tableViewChanged.subscribe((change) => changes.push(change));
    await fixture.whenStable();
    root = fixture.nativeElement as HTMLElement;
  }

  function texts(selector: string): string[] {
    return Array.from(root.querySelectorAll(selector)).map((element) => element.textContent.trim());
  }

  it('shows the four charts in reading order, each under an h3', async () => {
    await render();

    expect(texts('figure h3')).toEqual([
      'Hours by epic',
      'People load',
      'Hours by layer',
      'Hours by skill',
    ]);
  });

  it('prints epics with their key, layers and skills by name alone', async () => {
    await render();

    const figures = root.querySelectorAll('figure');
    expect(
      Array.from(figures[0].querySelectorAll('.bar-label')).map((label) =>
        label.textContent.trim(),
      ),
    ).toEqual(['E1 Foundations', 'E2 Dashboard']);
    expect(figures[2].querySelector('.bar-label')?.textContent.trim()).toBe('Backend');
    expect(figures[3].querySelector('.bar-label')?.textContent.trim()).toBe('C#');
  });

  it('names the table columns after what each chart splits by', async () => {
    await render();

    const heads = Array.from(root.querySelectorAll('figure')).map((figure) =>
      figure.querySelector('thead th')?.textContent.trim(),
    );
    expect(heads).toEqual(['Epic', 'Person', 'Layer', 'Skill']);
  });

  it('says there are no people in the People load figure only', async () => {
    await render({ peopleLoad: [] });

    expect(texts('.empty')).toEqual([
      'No people in the resource pool. Add people, then use Start new run.',
    ]);
  });

  it('shows the charts the owner chose as tables, and reports a toggle', async () => {
    await render({}, new Set<PlanChartId>(['layer']));

    const toggles = Array.from(root.querySelectorAll('button'));
    expect(toggles.map((toggle) => toggle.getAttribute('aria-pressed'))).toEqual([
      'false',
      'false',
      'true',
      'false',
    ]);

    toggles[1].click();
    expect(changes).toEqual([{ chart: 'people', on: true }]);
  });

  it('marks every figure busy while the plan is read again', async () => {
    await render();
    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    expect(root.querySelectorAll('figure[aria-busy="true"]')).toHaveLength(4);
    expect(requireElement(root, '.grid', HTMLElement)).toBeTruthy();
  });
});
