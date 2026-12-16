import { TestBed } from '@angular/core/testing';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  let service: ThemeService;

  beforeEach(() => {
    window.localStorage.clear();
    delete document.documentElement.dataset['theme'];
    service = TestBed.inject(ThemeService);
  });

  it('follows the system until a choice is made', () => {
    expect(service.current()).toBe('system');
    expect(document.documentElement.dataset['theme']).toBeUndefined();
  });

  it('cycles light → dark → system → light', () => {
    service.set('light');
    service.cycle();
    expect(service.current()).toBe('dark');
    service.cycle();
    expect(service.current()).toBe('system');
    service.cycle();
    expect(service.current()).toBe('light');
  });

  it('sets the data-theme attribute and stores the choice', () => {
    service.set('dark');

    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(window.localStorage.getItem('planforge-theme')).toBe('dark');
  });

  it('removes the attribute for system', () => {
    service.set('dark');
    service.set('system');

    expect(document.documentElement.dataset['theme']).toBeUndefined();
    expect(window.localStorage.getItem('planforge-theme')).toBe('system');
  });
});
