import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ReadOnlyVersionBannerComponent } from './read-only-version-banner.component';

describe('ReadOnlyVersionBannerComponent', () => {
  let fixture: ComponentFixture<ReadOnlyVersionBannerComponent>;
  let root: HTMLElement;
  let backs: number;
  let restores: number;

  async function render(canRestore = true): Promise<void> {
    fixture = TestBed.createComponent(ReadOnlyVersionBannerComponent);
    fixture.componentRef.setInput('number', 1);
    fixture.componentRef.setInput('latestNumber', 3);
    fixture.componentRef.setInput('canRestore', canRestore);
    backs = 0;
    restores = 0;
    fixture.componentInstance.backRequested.subscribe(() => backs++);
    fixture.componentInstance.restoreRequested.subscribe(() => restores++);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    await fixture.whenStable();
  }

  afterEach(() => {
    document.body.replaceChildren();
  });

  function button(label: string): HTMLButtonElement | undefined {
    return Array.from(root.querySelectorAll('button')).find(
      (candidate) => candidate.textContent.trim() === label,
    );
  }

  it('says which version is on screen and that it is read-only, and takes focus', async () => {
    await render();

    const text = root.querySelector('[data-banner-text]');
    expect(text?.textContent.trim()).toBe('You are viewing version 1 of 3. It is read-only.');
    expect(document.activeElement).toBe(text);
  });

  it('shows the history icon', async () => {
    await render();

    expect(root.querySelector('rm-icon')).not.toBeNull();
  });

  it('asks to go back and to restore', async () => {
    await render();

    button('Back to current version')?.click();
    button('Restore this version')?.click();

    expect(backs).toBe(1);
    expect(restores).toBe(1);
  });

  it('hides Restore when it cannot be restored', async () => {
    await render(false);

    expect(button('Restore this version')).toBeUndefined();
  });
});
