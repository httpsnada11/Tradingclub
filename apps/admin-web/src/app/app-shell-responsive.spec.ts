import { Component } from '@angular/core';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';
import { AuthService } from './core/auth.service';

@Component({ standalone: true, template: '<p>Dummy</p>' })
class DummyPageComponent {}

describe('App responsive mobile sidebar (UX-05)', () => {
  let fixture: ComponentFixture<App>;
  let router: Router;

  beforeEach(async () => {
    const authStub: Partial<AuthService> = {
      currentUser: (() => ({ email: 'admin@test.local' })) as unknown as AuthService['currentUser'],
      logout: jasmine.createSpy('logout'),
    };

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([
          { path: '', component: DummyPageComponent },
          { path: 'events', component: DummyPageComponent },
          { path: 'users', component: DummyPageComponent },
        ]),
        { provide: AuthService, useValue: authStub },
      ],
    }).compileComponents();

    router = TestBed.inject(Router);
    await router.navigateByUrl('/events');
    fixture = TestBed.createComponent(App);
    fixture.detectChanges();
  });

  it('starts closed with accessible toggle attributes', () => {
    const el = fixture.nativeElement as HTMLElement;
    const toggle = el.querySelector('.menu-toggle') as HTMLButtonElement;
    const sidebar = el.querySelector('#admin-sidebar') as HTMLElement;

    expect(toggle).toBeTruthy();
    expect(toggle.getAttribute('aria-controls')).toBe('admin-sidebar');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(toggle.getAttribute('aria-label')).toBe('Open navigation menu');
    expect(sidebar.classList.contains('open')).toBeFalse();
    expect(el.querySelector('.sidebar-backdrop')).toBeNull();
  });

  it('opens on toggle click and closes on Escape restoring focus', fakeAsync(() => {
    const el = fixture.nativeElement as HTMLElement;
    const toggle = el.querySelector('.menu-toggle') as HTMLButtonElement;
    const sidebar = el.querySelector('#admin-sidebar') as HTMLElement;

    toggle.click();
    fixture.detectChanges();
    tick();

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(toggle.getAttribute('aria-label')).toBe('Close navigation menu');
    expect(sidebar.classList.contains('open')).toBeTrue();
    expect(el.querySelector('.sidebar-backdrop')).toBeTruthy();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    tick();

    expect(sidebar.classList.contains('open')).toBeFalse();
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(el.querySelector('.sidebar-backdrop')).toBeNull();
    expect(document.activeElement).toBe(toggle);
  }));

  it('closes when clicking the backdrop', () => {
    const el = fixture.nativeElement as HTMLElement;
    const toggle = el.querySelector('.menu-toggle') as HTMLButtonElement;
    toggle.click();
    fixture.detectChanges();

    const backdrop = el.querySelector('.sidebar-backdrop') as HTMLElement;
    backdrop.click();
    fixture.detectChanges();

    expect(el.querySelector('#admin-sidebar')?.classList.contains('open')).toBeFalse();
    expect(el.querySelector('.sidebar-backdrop')).toBeNull();
  });

  it('closes after clicking a navigation link and on route change', fakeAsync(() => {
    const el = fixture.nativeElement as HTMLElement;
    const toggle = el.querySelector('.menu-toggle') as HTMLButtonElement;
    toggle.click();
    fixture.detectChanges();

    const usersLink = Array.from(el.querySelectorAll('.nav-link')).find((a) =>
      a.textContent?.includes('Users')
    ) as HTMLAnchorElement;
    expect(usersLink).toBeTruthy();
    usersLink.click();
    tick();
    fixture.detectChanges();

    expect(el.querySelector('#admin-sidebar')?.classList.contains('open')).toBeFalse();
  }));

  it('traps Tab and Shift+Tab inside the open mobile sidebar (UX-09)', fakeAsync(() => {
    const el = fixture.nativeElement as HTMLElement;
    const toggle = el.querySelector('.menu-toggle') as HTMLButtonElement;
    const sidebar = el.querySelector('#admin-sidebar') as HTMLElement;

    toggle.click();
    fixture.detectChanges();
    tick();

    const focusable = Array.from(
      sidebar.querySelectorAll<HTMLElement>('button:not([disabled]), a[href], [tabindex]:not([tabindex="-1"])')
    ).filter((node) => getComputedStyle(node).display !== 'none' && getComputedStyle(node).visibility !== 'hidden');
    expect(focusable.length).toBeGreaterThan(1);

    focusable[focusable.length - 1].focus();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Tab', bubbles: true, cancelable: true }));
    expect(document.activeElement).toBe(focusable[0]);

    document.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Tab', shiftKey: true, bubbles: true, cancelable: true })
    );
    expect(document.activeElement).toBe(focusable[focusable.length - 1]);
  }));
});
