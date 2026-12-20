import { Component, inject, ChangeDetectionStrategy, effect, ElementRef, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';

import { AuthService } from './core/auth.service';
import { I18nService } from './i18n/i18n.service';
import { LanguageSwitcherComponent } from './i18n/language-switcher.component';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, LanguageSwitcherComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <a class="da-skip-link" href="#main" (click)="skipToMain($event)">{{ i18n.t('app.skip') }}</a>
    @if (auth.user(); as user) {
      @if (!bare()) {
      <header class="da-appbar">
        <a class="da-appbar-home" routerLink="/drones" [attr.aria-label]="i18n.t('app.home')">
          <img class="da-appbar-logo" src="brand/droneaid-logo-circle.png" alt="" width="40" height="40" />
          <span class="da-appbar-title">DroneAid<small>Barcelona</small></span>
        </a>
        <span class="da-spacer"></span>
        <nav class="da-appnav" [attr.aria-label]="i18n.t('app.menu')">
          @if (auth.can('users.manage')) {
            <a class="da-btn da-btn-ghost da-btn-small da-on-blue" routerLink="/accounts" routerLinkActive="is-current" ariaCurrentWhenActive="page">{{ i18n.t('app.accounts') }}</a>
          }
          <a class="da-btn da-btn-ghost da-btn-small da-on-blue" routerLink="/change-password" routerLinkActive="is-current" ariaCurrentWhenActive="page">{{ i18n.t('app.changePassword') }}</a>
        </nav>
        <span class="da-user">
          <app-language-switcher />
          <span class="da-user-name">{{ user.userName }}</span>
          <span class="da-avatar" aria-hidden="true">{{ user.userName[0].toUpperCase() }}</span>
          <button type="button" class="da-btn da-btn-ghost da-btn-small da-on-blue" (click)="signOut()">
            {{ i18n.t('app.signOut') }}
          </button>
        </span>
      </header>
      <main id="main" #main tabindex="-1" class="da-container da-main"><router-outlet /></main>
      } @else {
        <main id="main" #main tabindex="-1"><router-outlet /></main>
      }
    } @else {
      <main id="main" #main tabindex="-1"><router-outlet /></main>
    }
  `
})
export class AppComponent {
  readonly auth = inject(AuthService);
  readonly i18n = inject(I18nService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly main = viewChild<ElementRef<HTMLElement>>('main');

  /** Key of the page title of the current route (set in app.routes.ts); changes after every navigation. */
  private readonly titleKey = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => {
        let current = this.route;
        while (current.firstChild) {
          current = current.firstChild;
        }
        return (current.snapshot.data['titleKey'] as string | undefined) ?? null;
      })
    ),
    { initialValue: null }
  );
  /** The donor page stands alone: a signed-in staff member who opens a donor link gets no staff menu around it. */
  readonly bare = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map((event) => event.urlAfterRedirects.startsWith('/donor/'))
    ),
    { initialValue: window.location.pathname.startsWith('/donor/') }
  );
  private navigations = 0;

  constructor() {
    // Every page has its own title (and it follows the language), so a screen reader announces a new page.
    effect(() => {
      const key = this.titleKey();
      document.title = key ? `${this.i18n.t(key)} – DroneAid Barcelona` : 'DroneAid Barcelona';
    });
    // A single-page app does not move the focus on navigation: put it on the new page, like a real page load.
    this.router.events.pipe(filter((event) => event instanceof NavigationEnd)).subscribe(() => {
      if (++this.navigations > 1) {
        setTimeout(() => this.main()?.nativeElement.focus({ preventScroll: true }));
      }
    });
  }

  skipToMain(event: Event): void {
    event.preventDefault();
    this.main()?.nativeElement.focus();
  }

  signOut(): void {
    this.auth.logout().subscribe(() => void this.router.navigateByUrl('/login'));
  }
}
