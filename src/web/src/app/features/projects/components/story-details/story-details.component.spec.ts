import { TestBed } from '@angular/core/testing';
import { toStoryDetails } from '../../data-access/plan-node-details';
import { planVersion } from '../../testing/planning.testing';
import { StoryDetailsComponent } from './story-details.component';

describe('StoryDetailsComponent', () => {
  async function render(): Promise<{
    root: HTMLElement;
    requested: string[];
    focus: () => void;
  }> {
    const plan = planVersion();
    const epic = plan.epics[0];
    const fixture = TestBed.createComponent(StoryDetailsComponent);
    fixture.componentRef.setInput('story', toStoryDetails(epic.stories[1], epic));
    const requested: string[] = [];
    fixture.componentInstance.epicRequested.subscribe((id) => requested.push(id));
    const root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
    return {
      root,
      requested,
      focus: () => {
        fixture.componentInstance.focusHeading();
      },
    };
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  it('names the story, its owner and why, and its assignees', async () => {
    const { root } = await render();
    const text = root.textContent.replace(/\s+/g, ' ');

    expect(root.querySelector('h3')?.textContent).toBe('S1.2 Services');
    expect(text).toContain('Anna Berg');
    expect(text).toContain('Owner is the person with the most assigned hours in this story.');
    expect(text).toContain('Ben Cole · 8 h');
  });

  it('links to its epic and asks for it on click', async () => {
    const { root, requested } = await render();
    const link = Array.from(root.querySelectorAll('button')).find((button) =>
      button.textContent.includes('E1'),
    );

    link?.click();

    expect(requested).toEqual(['E1']);
  });

  it('moves focus to the heading', async () => {
    const { focus } = await render();

    focus();

    expect(document.activeElement?.tagName).toBe('H3');
  });
});
