import { Component, inject, OnInit, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';

import { DonorService } from '../core/donor.service';
import { DonorDrone, statusClass } from '../core/models';
import { I18nService } from '../i18n/i18n.service';
import { LanguageSwitcherComponent } from '../i18n/language-switcher.component';

/**
 * What a donor sees: one drone, opened with a link and a passcode. No account, no app bar, no way to anything else.
 * The page works only for the link in its address: a cookie from another link is not used.
 */
@Component({
  selector: 'app-donor-view',
  imports: [ReactiveFormsModule, LanguageSwitcherComponent],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="donor-page">
      <header class="donor-head">
        <span class="da-appbar-title donor-brand">DroneAid<small>Barcelona</small></span>
        <app-language-switcher />
      </header>

      @if (drone(); as d) {
        <section class="da-card donor-card" aria-labelledby="donor-title">
          <p class="da-eyebrow">{{ i18n.t('donor.eyebrow') }}</p>
          @if (d.nickname) {
            <div class="head-code">{{ d.code }}</div>
          }
          <h1 id="donor-title" tabindex="-1">{{ d.nickname ?? d.code }}</h1>
          <div class="head-row">
            <span [class]="'da-status ' + statusClass(d.status)">{{ i18n.t('status.' + d.status) }}</span>
            <span class="da-pill head-pill">{{ i18n.t('type.' + d.type) }}</span>
            <span class="da-pill head-pill">{{ i18n.t('donor.statusSince', { when: i18n.date(d.statusChangedAtUtc) }) }}</span>
          </div>

          <h2>{{ i18n.t('detail.components') }}</h2>
          @if (d.components.length) {
            <ul class="donor-list">
              @for (component of d.components; track $index) {
                <li>
                  <b>{{ component.name }}</b>
                  @if (component.quantity > 1) {
                    <span> × {{ component.quantity }}</span>
                  }
                  @if (component.detail) {
                    <small class="da-hint"> – {{ component.detail }}</small>
                  }
                </li>
              }
            </ul>
          } @else {
            <p class="da-hint">{{ i18n.t('donor.noComponents') }}</p>
          }

          <h2>{{ i18n.t('detail.videos') }}</h2>
          @for (video of d.videos; track $index) {
            <div class="video">
              <a class="video-link" [href]="video.url" target="_blank" rel="noopener noreferrer">
                <span class="play" aria-hidden="true">
                  <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor"><path d="M8 5v14l11-7z" /></svg>
                </span>
                <span>
                  <b>{{ video.label || i18n.t('detail.videoDefaultLabel') }}</b>
                  <small>{{ host(video.url) }}{{ video.testedOn ? ' · ' + i18n.date(video.testedOn) : '' }}</small>
                </span>
              </a>
            </div>
          } @empty {
            <p class="da-hint">{{ i18n.t('detail.noVideos') }}</p>
          }

          <p class="da-hint">{{ i18n.t('donor.validUntil', { when: i18n.date(d.linkExpiresAtUtc) }) }}</p>
          <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="leave()">{{ i18n.t('donor.leave') }}</button>
        </section>
      } @else if (checking()) {
        <p class="da-hint" role="status">{{ i18n.t('common.loading') }}</p>
      } @else {
        <form class="da-card donor-card narrow-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <p class="da-eyebrow">{{ i18n.t('donor.eyebrow') }}</p>
          <h1 tabindex="-1">{{ i18n.t('donor.title') }}</h1>
          <p class="da-hint">{{ i18n.t('donor.hint') }}</p>
          <div class="da-field">
            <label for="passcode">{{ i18n.t('donor.passcode') }}</label>
            <input
              id="passcode"
              class="da-input"
              type="password"
              formControlName="passcode"
              autocomplete="off"
              [attr.aria-invalid]="form.controls.passcode.invalid && form.controls.passcode.touched"
              [attr.aria-describedby]="form.controls.passcode.invalid && form.controls.passcode.touched ? 'passcode-error' : null"
            />
            @if (form.controls.passcode.invalid && form.controls.passcode.touched) {
              <span id="passcode-error" class="da-error">{{ i18n.t('donor.passcodeError') }}</span>
            }
          </div>
          @if (error()) {
            <p class="da-error" role="alert">{{ error() }}</p>
          }
          <button type="submit" class="da-btn da-btn-accent" [disabled]="submitting()">
            {{ submitting() ? i18n.t('login.submitting') : i18n.t('donor.open') }}
          </button>
        </form>
      }
    </div>
  `
})
export class DonorViewComponent implements OnInit {
  private readonly donors = inject(DonorService);
  private readonly route = inject(ActivatedRoute);
  readonly i18n = inject(I18nService);
  readonly statusClass = statusClass;

  readonly form = inject(FormBuilder).nonNullable.group({ passcode: ['', Validators.required] });
  readonly drone = signal<DonorDrone | null>(null);
  readonly checking = signal(true);
  readonly submitting = signal(false);
  readonly error = signal('');
  private token = '';

  ngOnInit(): void {
    this.token = this.route.snapshot.paramMap.get('token') ?? '';
    // A donor who already entered the passcode (and reloads the page) goes straight to the drone.
    this.donors.drone(this.token).subscribe({
      next: (drone) => {
        this.drone.set(drone);
        this.checking.set(false);
        this.focusHeading();
      },
      error: () => this.checking.set(false)
    });
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    this.submitting.set(true);
    this.error.set('');
    this.donors.access(this.token, this.form.getRawValue().passcode).subscribe({
      next: () =>
        this.donors.drone(this.token).subscribe({
          next: (drone) => {
            this.drone.set(drone);
            this.submitting.set(false);
            this.focusHeading();
          },
          error: (error: unknown) => this.fail(error)
        }),
      error: (error: unknown) => this.fail(error)
    });
  }

  leave(): void {
    const done = (): void => {
      this.drone.set(null);
      setTimeout(() => document.getElementById('passcode')?.focus());
    };
    this.donors.leave().subscribe({ complete: done, error: done });
    this.form.reset();
  }

  /** The form or the card that had the focus is gone: put it on the new heading. */
  private focusHeading(): void {
    setTimeout(() => document.querySelector<HTMLElement>('.donor-card h1')?.focus());
  }

  host(url: string): string {
    try {
      return new URL(url).hostname.replace(/^www\./, '');
    } catch {
      return url;
    }
  }

  private fail(error: unknown): void {
    this.error.set(this.i18n.error(error, 'donor.failed'));
    this.submitting.set(false);
  }
}
