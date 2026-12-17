import { TestBed } from '@angular/core/testing';
import { Icon, type IconName } from './icon';

const NAMES: readonly IconName[] = [
  'pencil',
  'trash',
  'more',
  'swap',
  'close',
  'menu',
  'back',
  'upload',
  'warning',
  'done',
  'check',
  'chevron',
  'download',
  'nav-projects',
  'nav-pool',
  'nav-skills',
  'nav-settings',
  'ban',
  'clock',
  'collapse',
  'expand',
  'pin',
  'pin-off',
  'sun',
  'moon',
  'monitor',
  'history',
  'info',
  'lock',
  'message-square',
  'minus',
  'plus',
  'users',
  'app-window',
  'smartphone',
  'server',
  'cog',
  'database',
  'inbox',
  'hard-drive',
  'zap',
  'key-round',
  'box',
  'globe',
  'book-open',
];

describe('Icon', () => {
  function render(name: IconName): SVGElement {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', name);
    fixture.detectChanges();
    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg');
    if (svg === null) {
      throw new Error('No svg rendered');
    }
    return svg;
  }

  it.each(NAMES)('draws the %s icon', (name) => {
    expect(render(name).querySelectorAll('path, circle, rect').length).toBeGreaterThan(0);
  });

  it('is 16px, hidden from assistive technology and not focusable', () => {
    const svg = render('check');

    expect(svg.getAttribute('width')).toBe('16');
    expect(svg.getAttribute('height')).toBe('16');
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.getAttribute('focusable')).toBe('false');
    expect(svg.getAttribute('stroke')).toBe('currentColor');
  });

  it('draws different shapes for different names', () => {
    expect(render('pencil').innerHTML).not.toBe(render('trash').innerHTML);
  });
});
