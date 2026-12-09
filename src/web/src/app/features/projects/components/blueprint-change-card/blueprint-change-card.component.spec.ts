import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { type ProposedBlueprintChange } from '../../models/planning.model';
import { proposedChange } from '../../testing/blueprint-chat.testing';
import { BlueprintChangeCardComponent } from './blueprint-change-card.component';

describe('BlueprintChangeCardComponent', () => {
  async function render(
    change: ProposedBlueprintChange = proposedChange(),
    accepted = false,
  ): Promise<ComponentFixture<BlueprintChangeCardComponent>> {
    const fixture = TestBed.createComponent(BlueprintChangeCardComponent);
    fixture.componentRef.setInput('change', change);
    fixture.componentRef.setInput('accepted', accepted);
    await fixture.whenStable();
    return fixture;
  }

  function root(fixture: ComponentFixture<unknown>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(fixture: ComponentFixture<unknown>): HTMLButtonElement {
    return requireElement(root(fixture), 'button', HTMLButtonElement);
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('shows the layer, the replacement, the skill, the holders, the tag and the reason from the API', async () => {
    const fixture = await render();

    const text = root(fixture).textContent;
    expect(requireElement(root(fixture), 'h4', HTMLElement).textContent).toBe('Hosting');
    expect(text).toContain('Replace Kubernetes with Azure Container Apps');
    expect(text).toContain('Azure');
    expect(text).toContain('3 people in the pool hold this skill');
    expect(text).toContain('Tag if accepted:');
    expect(text).toContain('Pool-Aligned');
    expect(text).toContain('Runs containers without managing a cluster.');
    expect(text).not.toContain('Potential skill gap');
  });

  it('says one person holds the skill', async () => {
    const fixture = await render(proposedChange({ poolHolderCount: 1 }));

    expect(root(fixture).textContent).toContain('1 person in the pool holds this skill');
  });

  it('shows a change nobody can do as 0 holders with a gap, in text', async () => {
    const fixture = await render(
      proposedChange({ poolHolderCount: 0, originIfAccepted: 'Recommended', potentialGap: true }),
    );

    const text = root(fixture).textContent;
    expect(text).toContain('0 people in the pool hold this skill');
    expect(text).toContain('Potential skill gap');
    expect(text).toContain('Recommended');
    expect(root(fixture).querySelector('.holders.none')).not.toBeNull();
  });

  it('offers Accept, named for the technology and the layer, and reports it', async () => {
    const fixture = await render();
    const requested = vi.fn();
    fixture.componentInstance.acceptRequested.subscribe(requested);

    expect(button(fixture).textContent.trim()).toBe('Accept');
    expect(button(fixture).getAttribute('aria-label')).toBe(
      'Accept Azure Container Apps for Hosting',
    );
    button(fixture).click();

    expect(requested).toHaveBeenCalledOnce();
    expect(root(fixture).textContent).not.toContain('Accepted.');
  });

  it('shows Undo and the pending note once accepted, and reports Undo', async () => {
    const fixture = await render(proposedChange(), true);
    const undone = vi.fn();
    const accepted = vi.fn();
    fixture.componentInstance.undoRequested.subscribe(undone);
    fixture.componentInstance.acceptRequested.subscribe(accepted);

    expect(root(fixture).textContent).toContain('Accepted. Pending until you approve.');
    expect(button(fixture).textContent.trim()).toBe('Undo');
    expect(button(fixture).getAttribute('aria-label')).toBe(
      'Undo Azure Container Apps for Hosting',
    );
    button(fixture).click();

    expect(undone).toHaveBeenCalledOnce();
    expect(accepted).not.toHaveBeenCalled();
  });

  it('keeps the same button element, so focus stays on it, when it switches to Undo', async () => {
    const fixture = await render();
    document.body.append(root(fixture));
    const before = button(fixture);
    before.focus();

    fixture.componentRef.setInput('accepted', true);
    await fixture.whenStable();

    expect(button(fixture)).toBe(before);
    expect(document.activeElement).toBe(before);
  });
});
