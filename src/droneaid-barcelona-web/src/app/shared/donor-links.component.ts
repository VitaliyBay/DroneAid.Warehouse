import { Component, inject, input, OnInit, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { DonorService } from '../core/donor.service';
import { CreatedDonorLink, DonorLink } from '../core/models';
import { I18nService } from '../i18n/i18n.service';

/** The links a drone's donors use (shown to people who may manage donor links). */
@Component({
  selector: 'app-donor-links',
  imports: [ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <section class="da-card" aria-labelledby="donor-links-title">
      <h2 id="donor-links-title" tabindex="-1">{{ i18n.t('donorLinks.title') }}</h2>
      @if (!creating()) {
        <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="startCreate()"><span aria-hidden="true">＋ </span>{{ i18n.t('donorLinks.add') }}</button>
      }
      <p class="da-hint">{{ i18n.t('donorLinks.hint') }}</p>

      <div aria-live="polite">
        @if (message()) {
          <p class="da-ok">{{ message() }}</p>
        }
      </div>
      <div role="alert">
        @if (error()) {
          <p class="da-error">{{ error() }}</p>
        }
      </div>

      @if (issued(); as secret) {
        <div class="secret">
          <h3 #secretTitle tabindex="-1">{{ i18n.t('donorLinks.secretTitle') }}</h3>
          <p>{{ i18n.t('donorLinks.secretText') }}</p>
          <p class="secret-label">{{ i18n.t('donorLinks.linkLabel') }}</p>
          <p class="secret-value"><code data-testid="donor-link-url">{{ fullUrl(secret) }}</code></p>
          <p class="secret-label">{{ i18n.t('donorLinks.passcodeLabel') }}</p>
          <p class="secret-value"><code data-testid="donor-passcode">{{ secret.passcode }}</code></p>
          <div class="secret-actions">
            <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="copy(fullUrl(secret))">{{ i18n.t('donorLinks.copyLink') }}</button>
            <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="copy(secret.passcode)">{{ i18n.t('donorLinks.copyPasscode') }}</button>
            <button type="button" class="da-btn da-btn-ghost da-btn-small" (click)="issued.set(null)">{{ i18n.t('accounts.secretDone') }}</button>
          </div>
        </div>
      }

      @if (creating()) {
        <form class="editor" [formGroup]="createForm" (ngSubmit)="create()" novalidate [attr.aria-label]="i18n.t('donorLinks.add')">
          <div class="da-field">
            <label for="link-passcode">{{ i18n.t('donorLinks.passcode') }}</label>
            <input
              id="link-passcode"
              class="da-input"
              formControlName="passcode"
              autocomplete="off"
              [attr.aria-invalid]="createForm.controls.passcode.invalid"
              [attr.aria-describedby]="createForm.controls.passcode.invalid ? 'link-passcode-hint link-passcode-error' : 'link-passcode-hint'"
            />
            <span id="link-passcode-hint" class="da-hint">{{ i18n.t('donorLinks.passcodeHint') }}</span>
            @if (createForm.controls.passcode.invalid) {
              <span id="link-passcode-error" class="da-error">{{ i18n.t('error.donor.passcodeTooShort', { minimum: 6 }) }}</span>
            }
          </div>
          <div class="da-field">
            <label for="link-days">{{ i18n.t('donorLinks.validDays') }}</label>
            <input
              id="link-days"
              class="da-input"
              type="number"
              min="1"
              max="365"
              formControlName="validDays"
              [attr.aria-invalid]="createForm.controls.validDays.invalid"
              [attr.aria-describedby]="createForm.controls.validDays.invalid ? 'link-days-error' : null"
            />
            @if (createForm.controls.validDays.invalid) {
              <span id="link-days-error" class="da-error">{{ i18n.t('donorLinks.validDaysError') }}</span>
            }
          </div>
          <div class="editor-actions">
            <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="creating.set(false)">{{ i18n.t('common.cancel') }}</button>
            <button type="submit" class="da-btn da-btn-small" [disabled]="saving()">{{ i18n.t('donorLinks.create') }}</button>
          </div>
        </form>
      }

      <ul class="donor-links" [attr.aria-label]="i18n.t('donorLinks.title')">
        @for (link of links(); track link.id) {
          <li>
            <div class="donor-link-head">
              <span class="da-pill donor-pill" [class.pill-warn]="link.status !== 'Active'">{{ i18n.t('donorLinks.status.' + link.status) }}</span>
              <span class="da-hint">{{ i18n.t('donorLinks.created', { when: i18n.date(link.createdAtUtc) }) }} · {{ i18n.t('donorLinks.expires', { when: i18n.date(link.expiresAtUtc) }) }}</span>
            </div>
            <div class="account-actions">
              @if (link.status !== 'Revoked') {
                <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="renew(link)">{{ i18n.t('donorLinks.renew') }}</button>
                <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="startPasscode(link)">{{ i18n.t('donorLinks.changePasscode') }}</button>
                <button type="button" class="da-btn da-btn-ghost da-btn-small" (click)="revoke(link)">{{ i18n.t('donorLinks.revoke') }}</button>
              }
            </div>
            @if (passcodeFor()?.id === link.id && link.status !== 'Revoked') {
              <form class="editor" [formGroup]="passcodeForm" (ngSubmit)="savePasscode(link)" novalidate [attr.aria-label]="i18n.t('donorLinks.changePasscode')">
                <div class="da-field">
                  <label [for]="'passcode-' + link.id">{{ i18n.t('donorLinks.newPasscode') }}</label>
                  <input [id]="'passcode-' + link.id" class="da-input" formControlName="passcode" autocomplete="off" />
                </div>
                <div class="editor-actions">
                  <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="passcodeFor.set(null)">{{ i18n.t('common.cancel') }}</button>
                  <button type="submit" class="da-btn da-btn-small" [disabled]="saving()">{{ i18n.t('accounts.save') }}</button>
                </div>
              </form>
            }
          </li>
        } @empty {
          <li class="da-hint">{{ i18n.t('donorLinks.none') }}</li>
        }
      </ul>
    </section>
  `
})
export class DonorLinksComponent implements OnInit {
  readonly droneId = input.required<string>();
  private readonly donors = inject(DonorService);
  readonly i18n = inject(I18nService);
  private readonly fb = inject(FormBuilder).nonNullable;

  readonly links = signal<DonorLink[]>([]);
  readonly creating = signal(false);
  readonly saving = signal(false);
  readonly issued = signal<CreatedDonorLink | null>(null);
  readonly passcodeFor = signal<DonorLink | null>(null);
  readonly message = signal('');
  readonly error = signal('');

  readonly createForm = this.fb.group({
    passcode: ['', [Validators.maxLength(100), (control) => (control.value.trim() !== '' && control.value.trim().length < 6 ? { short: true } : null)]],
    validDays: [30, [Validators.required, Validators.min(1), Validators.max(365)]]
  });
  readonly passcodeForm = this.fb.group({ passcode: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(100)]] });

  ngOnInit(): void {
    this.reload();
  }

  fullUrl(link: CreatedDonorLink): string {
    return `${window.location.origin}${link.path}`;
  }

  private reload(): void {
    this.donors.list(this.droneId()).subscribe({
      next: (links) => this.links.set(links),
      error: (error: unknown) => this.error.set(this.i18n.error(error, 'donorLinks.failed'))
    });
  }

  startCreate(): void {
    this.createForm.reset({ passcode: '', validDays: 30 });
    this.creating.set(true);
    this.notices();
    setTimeout(() => document.getElementById('link-passcode')?.focus());
  }

  create(): void {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      setTimeout(() => document.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus());
      return;
    }
    const { passcode, validDays } = this.createForm.getRawValue();
    this.saving.set(true);
    this.notices();
    this.donors.create(this.droneId(), passcode.trim() || null, validDays).subscribe({
      next: (created) => {
        this.issued.set(created);
        this.creating.set(false);
        this.saving.set(false);
        this.reload();
        setTimeout(() => document.querySelector<HTMLElement>('#donor-links-title ~ .secret h3')?.focus());
      },
      error: (error: unknown) => this.fail(error)
    });
  }

  renew(link: DonorLink): void {
    this.notices();
    this.donors.renew(link.id, 30).subscribe({
      next: () => {
        this.message.set(this.i18n.t('donorLinks.renewed'));
        this.reload();
      },
      error: (error: unknown) => this.fail(error)
    });
  }

  revoke(link: DonorLink): void {
    if (!window.confirm(this.i18n.t('donorLinks.revokeConfirm'))) {
      return;
    }
    this.notices();
    this.donors.revoke(link.id).subscribe({
      next: () => {
        this.message.set(this.i18n.t('donorLinks.revoked'));
        this.passcodeFor.set(null);
        this.reload();
        setTimeout(() => document.getElementById('donor-links-title')?.focus());
      },
      error: (error: unknown) => this.fail(error)
    });
  }

  startPasscode(link: DonorLink): void {
    this.passcodeForm.reset({ passcode: '' });
    this.passcodeFor.set(link);
    this.notices();
    setTimeout(() => document.getElementById('passcode-' + link.id)?.focus());
  }

  savePasscode(link: DonorLink): void {
    if (this.passcodeForm.invalid) {
      this.passcodeForm.markAllAsTouched();
      this.error.set(this.i18n.t('error.donor.passcodeTooShort', { minimum: 6 }));
      return;
    }
    this.saving.set(true);
    this.notices();
    this.donors.changePasscode(link.id, this.passcodeForm.getRawValue().passcode.trim()).subscribe({
      next: () => {
        this.message.set(this.i18n.t('donorLinks.passcodeChanged'));
        this.passcodeFor.set(null);
        this.saving.set(false);
        this.reload();
      },
      error: (error: unknown) => this.fail(error)
    });
  }

  copy(text: string): void {
    const clipboard = navigator.clipboard as Clipboard | undefined;
    if (!clipboard) {
      this.error.set(this.i18n.t('donorLinks.copyFailed'));
      return;
    }
    clipboard.writeText(text).then(
      () => this.message.set(this.i18n.t('accounts.copied')),
      () => this.error.set(this.i18n.t('donorLinks.copyFailed'))
    );
  }

  private fail(error: unknown): void {
    this.error.set(this.i18n.error(error, 'donorLinks.failed'));
    this.saving.set(false);
  }

  private notices(): void {
    this.message.set('');
    this.error.set('');
  }
}
