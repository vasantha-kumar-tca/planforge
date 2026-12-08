import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ChoiceSwap, type TechChoice } from '../../models/planning.model';
import { databaseChoice, externalReference, techChoice } from '../../testing/planning.testing';
import { ChoiceDetailsComponent } from './choice-details.component';

const swap: ChoiceSwap = {
  layer: 'Hosting',
  technology: 'AWS',
  skillName: 'Amazon Web Services',
  mandatedSwapConfirmed: true,
};

describe('ChoiceDetailsComponent', () => {
  async function render(
    choice: TechChoice,
    pending: ChoiceSwap | null = null,
  ): Promise<ComponentFixture<ChoiceDetailsComponent>> {
    const fixture = TestBed.createComponent(ChoiceDetailsComponent);
    fixture.componentRef.setInput('choice', choice);
    fixture.componentRef.setInput('swap', pending);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function facts(fixture: ComponentFixture<unknown>): Record<string, string> {
    const terms = Array.from(root(fixture).querySelectorAll('dt'));
    const values = Array.from(root(fixture).querySelectorAll('dd'));
    return Object.fromEntries(
      terms.map((term, index) => [term.textContent, values[index]?.textContent ?? '']),
    );
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('lists the facts of the choice under its layer heading', async () => {
    const fixture = await render(techChoice());

    expect(requireElement(root(fixture), 'h3', HTMLHeadingElement).textContent).toBe('Hosting');
    expect(facts(fixture)).toEqual({
      Technology: 'Azure App Service',
      Source: 'Mandated',
      'Pool holders': '2',
      Skill: 'Azure',
      Status: 'Covered by the pool',
    });
  });

  it('says so when the choice is a potential gap', async () => {
    const fixture = await render(techChoice({ potentialGap: true }));

    expect(facts(fixture)['Status']).toBe('Potential gap');
    expect(requireElement(root(fixture), 'dd.gap', HTMLElement).textContent).toBe('Potential gap');
  });

  it('shows why it was proposed and quotes the documents as evidence', async () => {
    const fixture = await render(techChoice());

    expect(root(fixture).textContent).toContain('The requirements name Azure.');
    const quote = requireElement(root(fixture), 'figure', HTMLElement);
    expect(quote.querySelector('blockquote')?.textContent).toBe('The system must run on Azure.');
    expect(quote.querySelector('figcaption')?.textContent).toBe('spec.pdf, Page 2');
  });

  it('says when there is no quote', async () => {
    const fixture = await render(databaseChoice());

    expect(root(fixture).querySelector('figure')).toBeNull();
    expect(root(fixture).textContent).toContain('No quote from the documents for this choice.');
  });

  it('shows the swap that replaced the proposal as already applied', async () => {
    const fixture = await render(
      techChoice({
        technology: 'AWS',
        replaces: {
          technology: 'Azure App Service',
          origin: 'Mandated',
          mandatedSwapConfirmed: true,
        },
      }),
    );

    expect(root(fixture).textContent).toContain(
      'Replaces Azure App Service (Mandated). Mandated swap confirmed.',
    );
  });

  it('shows a pending swap instead of the proposal, with nothing known until approval', async () => {
    const fixture = await render(techChoice(), swap);

    expect(facts(fixture)).toEqual({
      Technology: 'AWS',
      Source: 'Your choice',
      'Pool holders': 'Known after approval',
      Skill: 'Amazon Web Services',
      Status: 'Swap pending',
    });
    expect(root(fixture).textContent).toContain('Replaces Azure App Service (Mandated).');
    expect(root(fixture).querySelector('section')).toBeNull();
  });

  it('can move focus to the layer heading', async () => {
    const fixture = await render(techChoice());
    document.body.append(root(fixture));

    fixture.componentInstance.focusHeading();

    expect(document.activeElement).toBe(requireElement(root(fixture), 'h3', HTMLHeadingElement));
  });

  describe('sources', () => {
    it('lists the pages a tool returned under a Sources heading after the evidence', async () => {
      const fixture = await render(techChoice({ references: [externalReference()] }));

      const headings = Array.from(root(fixture).querySelectorAll('h4')).map((h) => h.textContent);
      expect(headings).toEqual(['Why', 'Evidence', 'Sources']);
      expect(root(fixture).querySelector('rm-source-links a')?.textContent).toContain(
        'Overview of ASP.NET Core',
      );
    });

    it('leaves the section out when nothing was cited', async () => {
      const fixture = await render(techChoice());

      expect(root(fixture).textContent).not.toContain('Sources');
    });

    it('leaves the section out while a swap is pending', async () => {
      const fixture = await render(techChoice({ references: [externalReference()] }), swap);

      expect(root(fixture).textContent).not.toContain('Sources');
    });
  });
});
