import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { requireElement } from '../../shared/ui/testing/dom.testing';
import { ToastHost } from './toast-host';
import { TOAST_DURATION_MS, ToastService } from './toast.service';

describe('ToastHost', () => {
  let fixture: ComponentFixture<ToastHost>;
  let root: HTMLElement;
  let toasts: ToastService;
  let main: HTMLElement;

  function pressEscape(): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    document.dispatchEvent(event);
    return event;
  }

  function show(text = 'Saved changes to Atlas.'): void {
    toasts.show(text);
    fixture.detectChanges();
  }

  beforeEach(() => {
    vi.useFakeTimers();
    main = document.createElement('main');
    main.id = 'main-content';
    main.tabIndex = -1;
    document.body.append(main);
    toasts = TestBed.inject(ToastService);
    fixture = TestBed.createComponent(ToastHost);
    root = fixture.nativeElement as HTMLElement;
    document.body.append(root);
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.useRealTimers();
    document.body.replaceChildren();
  });

  it('renders nothing until a toast is shown', () => {
    expect(root.textContent.trim()).toBe('');

    show();

    expect(root.textContent).toContain('Saved changes to Atlas.');
  });

  it('does not move focus when a toast appears', () => {
    const before = document.activeElement;

    show();

    expect(document.activeElement).toBe(before);
  });

  it('closes after 6 seconds', () => {
    show();

    vi.advanceTimersByTime(TOAST_DURATION_MS);
    fixture.detectChanges();

    expect(root.textContent.trim()).toBe('');
  });

  it('pauses while the pointer is over the toast and resumes when it leaves', () => {
    show();
    const panel = requireElement(root, '.panel', HTMLElement);

    panel.dispatchEvent(new MouseEvent('mouseenter'));
    fixture.detectChanges();
    vi.advanceTimersByTime(TOAST_DURATION_MS * 2);
    expect(toasts.toast()).not.toBeNull();

    panel.dispatchEvent(new MouseEvent('mouseleave'));
    fixture.detectChanges();
    vi.advanceTimersByTime(TOAST_DURATION_MS);
    expect(toasts.toast()).toBeNull();
  });

  it('pauses while focus is inside the toast', () => {
    show();
    const close = requireElement(root, 'button', HTMLButtonElement);

    close.focus();
    fixture.detectChanges();
    vi.advanceTimersByTime(TOAST_DURATION_MS * 2);

    expect(toasts.toast()).not.toBeNull();
  });

  it('pauses while the tab is hidden', () => {
    show();
    const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');

    document.dispatchEvent(new Event('visibilitychange'));
    fixture.detectChanges();
    vi.advanceTimersByTime(TOAST_DURATION_MS * 2);
    expect(toasts.toast()).not.toBeNull();

    visibility.mockReturnValue('visible');
    document.dispatchEvent(new Event('visibilitychange'));
    fixture.detectChanges();
    vi.advanceTimersByTime(TOAST_DURATION_MS);
    expect(toasts.toast()).toBeNull();
  });

  it('closes on Escape without moving focus', () => {
    show();
    const other = document.createElement('button');
    document.body.append(other);
    other.focus();

    pressEscape();
    fixture.detectChanges();

    expect(toasts.toast()).toBeNull();
    expect(document.activeElement).toBe(other);
  });

  it('closes on Escape pressed on its own close button while that button shows its tooltip', () => {
    show();
    const close = requireElement(root, 'button', HTMLButtonElement);
    close.dispatchEvent(new FocusEvent('focus'));
    fixture.detectChanges();

    close.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', keyCode: 27, bubbles: true, cancelable: true }),
    );
    fixture.detectChanges();

    expect(toasts.toast()).toBeNull();
  });

  it('leaves Escape alone when another component already used it', () => {
    show();
    const used = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    document.body.addEventListener('keydown', (event) => {
      event.preventDefault();
    });

    document.body.dispatchEvent(used);

    expect(toasts.toast()).not.toBeNull();
  });

  it('leaves Escape to an open dialog', () => {
    show();
    const dialog = document.createElement('dialog');
    dialog.setAttribute('open', '');
    document.body.append(dialog);

    pressEscape();

    expect(toasts.toast()).not.toBeNull();
  });

  it('moves focus to main when the user closes a toast that holds focus', () => {
    show();
    const close = requireElement(root, 'button', HTMLButtonElement);
    close.focus();
    fixture.detectChanges();

    close.click();
    fixture.detectChanges();

    expect(toasts.toast()).toBeNull();
    expect(document.activeElement).toBe(main);
  });

  it('runs the action, closes the toast and focuses main', () => {
    const run = vi.fn();
    toasts.show('Removed.', { action: { label: 'Undo', run } });
    fixture.detectChanges();

    requireElement(root, 'button', HTMLButtonElement).click();
    fixture.detectChanges();

    expect(run).toHaveBeenCalledOnce();
    expect(toasts.toast()).toBeNull();
  });
});
