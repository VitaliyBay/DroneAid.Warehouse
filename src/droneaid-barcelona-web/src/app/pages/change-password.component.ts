import { Component, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';

import { AuthService } from '../core/auth.service';
import { I18nService } from '../i18n/i18n.service';

const MINIMUM_LENGTH = 12;

@Component({
  selector: 'app-change-password',
  imports: [ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <form class="da-card narrow-card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <h1>{{ i18n.t('password.title') }}</h1>
      @if (auth.user()?.mustChangePassword) {
        <p class="da-hint" role="status">{{ i18n.t('password.mustChange') }}</p>
      }
      <p class="da-hint">{{ i18n.t('password.rules', { min: minimum }) }}</p>

      <div class="da-field">
        <label for="currentPassword">{{ i18n.t('password.current') }}</label>
        <input
          id="currentPassword"
          class="da-input"
          type="password"
          formControlName="currentPassword"
          autocomplete="current-password"
          [attr.aria-invalid]="showError('currentPassword')"
          [attr.aria-describedby]="showError('currentPassword') ? 'currentPassword-error' : null"
        />
        @if (showError('currentPassword')) {
          <span id="currentPassword-error" class="da-error">{{ i18n.t('password.currentError') }}</span>
        }
      </div>
      <div class="da-field">
        <label for="newPassword">{{ i18n.t('password.new') }}</label>
        <input
          id="newPassword"
          class="da-input"
          type="password"
          formControlName="newPassword"
          autocomplete="new-password"
          [attr.aria-invalid]="showError('newPassword')"
          [attr.aria-describedby]="showError('newPassword') ? 'newPassword-error' : null"
        />
        @if (showError('newPassword')) {
          <span id="newPassword-error" class="da-error">{{ i18n.t('password.newError', { min: minimum }) }}</span>
        }
      </div>
      <div class="da-field">
        <label for="repeatPassword">{{ i18n.t('password.repeat') }}</label>
        <input
          id="repeatPassword"
          class="da-input"
          type="password"
          formControlName="repeatPassword"
          autocomplete="new-password"
          [attr.aria-invalid]="mismatch()"
          [attr.aria-describedby]="mismatch() ? 'repeatPassword-error' : null"
        />
        @if (mismatch()) {
          <span id="repeatPassword-error" class="da-error">{{ i18n.t('password.repeatError') }}</span>
        }
      </div>

      @if (error()) {
        <p class="da-error" role="alert">{{ error() }}</p>
      }
      <button class="da-btn da-btn-accent" type="submit" [disabled]="submitting()">
        {{ submitting() ? i18n.t('password.saving') : i18n.t('password.save') }}
      </button>
    </form>
  `
})
export class ChangePasswordComponent {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly i18n = inject(I18nService);
  readonly minimum = MINIMUM_LENGTH;

  readonly form = inject(FormBuilder).nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(MINIMUM_LENGTH), Validators.maxLength(256)]],
    repeatPassword: ['', Validators.required]
  });
  readonly submitting = signal(false);
  readonly error = signal('');

  showError(name: 'currentPassword' | 'newPassword'): boolean {
    const control = this.form.controls[name];
    return control.invalid && (control.touched || control.dirty);
  }

  mismatch(): boolean {
    const { newPassword, repeatPassword } = this.form.controls;
    return repeatPassword.touched && repeatPassword.value !== newPassword.value;
  }

  submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.mismatch()) {
      return;
    }
    this.submitting.set(true);
    this.error.set('');
    const { currentPassword, newPassword } = this.form.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).subscribe({
      next: () => void this.router.navigateByUrl('/drones'),
      error: (error: unknown) => {
        this.error.set(this.i18n.error(error, 'password.failed'));
        this.submitting.set(false);
      }
    });
  }
}
