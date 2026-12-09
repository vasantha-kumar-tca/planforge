import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { type ChoiceSwap } from '../../models/planning.model';
import { databaseChoice, techChoice } from '../../testing/planning.testing';
import { swapChatView } from '../../testing/swap-chat.testing';
import { SwapFlowComponent } from './swap-flow.component';

interface Rendered {
  readonly fixture: ComponentFixture<SwapFlowComponent>;
  readonly swaps: ChoiceSwap[];
  readonly cancelled: () => number;
}

describe('SwapFlowComponent', () => {
  async function render(mandated: boolean): Promise<Rendered> {
    const fixture = TestBed.createComponent(SwapFlowComponent);
    fixture.componentRef.setInput('choice', mandated ? techChoice() : databaseChoice());
    fixture.componentRef.setInput('chat', swapChatView());
    const swaps: ChoiceSwap[] = [];
    let cancelledCount = 0;
    fixture.componentInstance.swapped.subscribe((swap) => swaps.push(swap));
    fixture.componentInstance.cancelled.subscribe(() => {
      cancelledCount += 1;
    });
    await fixture.whenStable();
    return { fixture, swaps, cancelled: () => cancelledCount };
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function fill(fixture: ComponentFixture<unknown>): void {
    const fields = Array.from(root(fixture).querySelectorAll('input'));
    for (const [index, value] of ['AWS', 'Amazon Web Services'].entries()) {
      const field = fields.at(index);
      if (field === undefined) {
        throw new Error('The field is missing.');
      }
      field.value = value;
      field.dispatchEvent(new Event('input'));
    }
  }

  function pressButton(fixture: ComponentFixture<unknown>, label: string): void {
    Array.from(root(fixture).querySelectorAll('button'))
      .find((candidate) => candidate.textContent.trim() === label)
      ?.click();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('hands a swap of a proposed choice back at once', async () => {
    const { fixture, swaps } = await render(false);
    fill(fixture);
    pressButton(fixture, 'Save swap');

    expect(swaps).toEqual([
      {
        layer: 'Database',
        technology: 'AWS',
        skillName: 'Amazon Web Services',
        mandatedSwapConfirmed: false,
      },
    ]);
  });

  it('asks again before replacing a Mandated technology, and then confirms it', async () => {
    const { fixture, swaps } = await render(true);
    fill(fixture);
    pressButton(fixture, 'Save swap');
    await fixture.whenStable();

    expect(swaps).toEqual([]);
    expect(root(fixture).textContent).toContain('Replace Mandated technology Azure App Service?');

    pressButton(fixture, 'Replace Mandated choice');

    expect(swaps).toEqual([
      {
        layer: 'Hosting',
        technology: 'AWS',
        skillName: 'Amazon Web Services',
        mandatedSwapConfirmed: true,
      },
    ]);
  });

  it('reports a cancel from the form', async () => {
    const { fixture, swaps, cancelled } = await render(false);

    pressButton(fixture, 'Cancel');

    expect(cancelled()).toBe(1);
    expect(swaps).toEqual([]);
  });
});
