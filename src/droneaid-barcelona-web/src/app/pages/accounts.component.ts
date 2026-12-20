import { Component, DestroyRef, ElementRef, inject, OnInit, signal, ChangeDetectionStrategy, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { AuthService } from '../core/auth.service';
import {
  PERMISSIONS,
  Permission,
  RoleInfo,
  RoleName,
  UserAccount,
  UserWithTemporaryPassword
} from '../core/models';
import { UserService } from '../core/user.service';
import { I18nService } from '../i18n/i18n.service';

/** Accounts: who may sign in, with which role, and which individual permissions differ from that role. */
@Component({
  selector: 'app-accounts',
  imports: [ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="page-head">
      <div>
        <p class="da-eyebrow">{{ i18n.t('accounts.eyebrow') }}</p>
        <h1>{{ i18n.t('accounts.title') }}</h1>
        <p class="page-sub">{{ i18n.t('accounts.intro') }}</p>
      </div>
      <button type="button" class="da-btn da-btn-accent" [disabled]="!rolesLoaded()" (click)="startCreate()">＋ {{ i18n.t('accounts.add') }}</button>
    </div>

    @if (issued(); as secret) {
      <section class="da-card secret" role="alert" aria-labelledby="secret-title">
        <h2 id="secret-title" #secretTitle tabindex="-1">{{ i18n.t('accounts.secretTitle', { name: secret.user.userName }) }}</h2>
        <p>{{ i18n.t('accounts.secretText') }}</p>
        <p class="secret-value"><code data-testid="temporary-password">{{ secret.temporaryPassword }}</code></p>
        <div class="secret-actions">
          <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="copy(secret.temporaryPassword)">
            {{ i18n.t('accounts.copy') }}
          </button>
          <button type="button" class="da-btn da-btn-ghost da-btn-small" (click)="issued.set(null)">
            {{ i18n.t('accounts.secretDone') }}
          </button>
        </div>
      </section>
    }
    @if (message()) {
      <p class="da-ok" role="status">{{ message() }}</p>
    }
    @if (error()) {
      <p class="da-error" role="alert">{{ error() }}</p>
    }

    @if (creating()) {
      <form class="da-card editor" [formGroup]="createForm" (ngSubmit)="create()" novalidate>
        <h2>{{ i18n.t('accounts.add') }}</h2>
        <div class="da-field">
          <label for="new-userName">{{ i18n.t('accounts.userName') }}</label>
          <input
            id="new-userName"
            class="da-input"
            formControlName="userName"
            autocomplete="off"
            [attr.aria-invalid]="createForm.controls.userName.invalid && createForm.controls.userName.touched"
            [attr.aria-describedby]="createForm.controls.userName.invalid && createForm.controls.userName.touched ? 'new-userName-hint new-userName-error' : 'new-userName-hint'"
          />
          <span id="new-userName-hint" class="da-hint">{{ i18n.t('accounts.userNameHint') }}</span>
          @if (createForm.controls.userName.invalid && createForm.controls.userName.touched) {
            <span id="new-userName-error" class="da-error">{{ i18n.t('accounts.userNameError') }}</span>
          }
        </div>
        <div class="da-field">
          <label for="new-role">{{ i18n.t('accounts.role') }}</label>
          <select id="new-role" class="da-select" formControlName="role">
            @for (info of roles(); track info.role) {
              <option [value]="info.role">{{ i18n.t('role.' + info.role) }}</option>
            }
          </select>
        </div>
        <div class="editor-actions">
          <button type="button" class="da-btn da-btn-secondary" (click)="creating.set(false)">{{ i18n.t('common.cancel') }}</button>
          <button type="submit" class="da-btn" [disabled]="saving()">{{ i18n.t('accounts.create') }}</button>
        </div>
      </form>
    }

    @if (loading()) {
      <p class="da-hint" role="status">{{ i18n.t('accounts.loading') }}</p>
    }
    <ul class="accounts" [attr.aria-label]="i18n.t('accounts.listLabel')">
      @for (account of accounts(); track account.id) {
        <li class="da-card account">
          <div class="account-head">
            <div>
              <h2>{{ account.userName }}</h2>
              <p class="da-hint">{{ i18n.t('role.' + account.role) }}</p>
            </div>
            <div class="account-flags">
              @if (!account.isActive) {
                <span class="da-pill pill-warn">{{ i18n.t('accounts.deactivated') }}</span>
              } @else if (account.lockedUntilUtc) {
                <span class="da-pill pill-warn">{{ i18n.t('accounts.locked') }}</span>
              }
              @if (account.mustChangePassword) {
                <span class="da-pill">{{ i18n.t('accounts.mustChange') }}</span>
              }
              @if (account.id === ownId()) {
                <span class="da-pill">{{ i18n.t('accounts.you') }}</span>
              }
            </div>
          </div>
          <p class="da-hint">
            {{ i18n.t('accounts.can') }}
            @for (permission of account.permissions; track permission; let last = $last) {
              {{ i18n.t('permission.' + permission) }}{{ last ? '' : ', ' }}
            } @empty {
              {{ i18n.t('accounts.nothing') }}
            }
          </p>
          <div class="account-actions">
            <button
              type="button"
              class="da-btn da-btn-secondary da-btn-small"
              (click)="startEdit(account)"
              [disabled]="!rolesLoaded()"
              [attr.aria-label]="i18n.t('accounts.editAria', { name: account.userName })"
            >
              ✎ {{ i18n.t('common.edit') }}
            </button>
            @if (account.id !== ownId()) {
              <button
                type="button"
                class="da-btn da-btn-ghost da-btn-small"
                [disabled]="resetting()"
                (click)="resetPassword(account)"
                [attr.aria-label]="i18n.t('accounts.resetAria', { name: account.userName })"
              >
                {{ i18n.t('accounts.reset') }}
              </button>
            }
          </div>

          @if (editing()?.id === account.id) {
            <form class="editor" [formGroup]="editForm" (ngSubmit)="save(account)" novalidate [attr.aria-label]="i18n.t('accounts.editAria', { name: account.userName })">
              <div class="da-field">
                <label [for]="'role-' + account.id">{{ i18n.t('accounts.role') }}</label>
                <select
                  [id]="'role-' + account.id"
                  class="da-select"
                  formControlName="role"
                >
                  @for (info of roles(); track info.role) {
                    <option [value]="info.role">{{ i18n.t('role.' + info.role) }}</option>
                  }
                </select>
              </div>
              <label class="check">
                <input type="checkbox" formControlName="isActive" />
                <span>{{ i18n.t('accounts.active') }}</span>
              </label>
              <fieldset class="da-field permissions">
                <legend class="da-label">{{ i18n.t('accounts.permissions') }}</legend>
                @if (editForm.controls.role.value === 'SuperAdmin') {
                  <p class="da-hint">{{ i18n.t('accounts.superAdminAll') }}</p>
                } @else {
                  <p class="da-hint">{{ i18n.t('accounts.permissionsHint') }}</p>
                }
                @for (permission of allPermissions; track permission) {
                  <label class="check">
                    <input
                      type="checkbox"
                      [checked]="isChecked(permission)"
                      [disabled]="editForm.controls.role.value === 'SuperAdmin'"
                      (change)="toggle(permission, $event)"
                    />
                    <span>
                      {{ i18n.t('permission.' + permission) }}
                      @if (differs(permission)) {
                        <em class="da-hint">({{ i18n.t(isChecked(permission) ? 'accounts.extra' : 'accounts.removed') }})</em>
                      }
                    </span>
                  </label>
                }
              </fieldset>
              <div class="editor-actions">
                <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="editing.set(null)">{{ i18n.t('common.cancel') }}</button>
                <button type="submit" class="da-btn da-btn-small" [disabled]="saving()">{{ i18n.t('accounts.save') }}</button>
              </div>
            </form>
          }
        </li>
      }
    </ul>
  `
})
export class AccountsComponent implements OnInit {
  private readonly users = inject(UserService);
  private readonly auth = inject(AuthService);
  readonly i18n = inject(I18nService);
  private readonly fb = inject(FormBuilder).nonNullable;

  readonly allPermissions = PERMISSIONS;
  readonly accounts = signal<UserAccount[]>([]);
  readonly roles = signal<RoleInfo[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly creating = signal(false);
  readonly editing = signal<UserAccount | null>(null);
  readonly issued = signal<UserWithTemporaryPassword | null>(null);
  readonly message = signal('');
  readonly error = signal('');
  readonly checked = signal<Set<Permission>>(new Set());
  readonly rolesLoaded = signal(false);
  readonly resetting = signal(false);
  private readonly secretTitle = viewChild<ElementRef<HTMLElement>>('secretTitle');
  private readonly destroyRef = inject(DestroyRef);

  readonly createForm = this.fb.group({
    userName: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(100)]],
    role: ['Mentor' as RoleName]
  });
  readonly editForm = this.fb.group({
    role: ['Mentor' as RoleName],
    isActive: [true]
  });

  ownId(): string | undefined {
    const name = this.auth.user()?.userName.toLowerCase();
    return this.accounts().find((account) => account.userName.toLowerCase() === name)?.id;
  }

  ngOnInit(): void {
    // A new role starts from that role's own permissions again (no leftover exceptions).
    this.editForm.controls.role.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((role) =>
      this.checked.set(new Set(this.rolePermissions(role)))
    );
    this.users.roles().subscribe({
      next: (roles) => {
        this.roles.set(roles);
        this.rolesLoaded.set(true);
      },
      error: (error: unknown) => this.error.set(this.i18n.error(error, 'accounts.loadFailed'))
    });
    this.reload();
  }

  private reload(): void {
    this.users.list().subscribe({
      next: (accounts) => {
        this.accounts.set(accounts);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(this.i18n.error(error, 'accounts.loadFailed'));
        this.loading.set(false);
      }
    });
  }

  private rolePermissions(role: RoleName): Permission[] {
    return this.roles().find((info) => info.role === role)?.permissions ?? [];
  }

  startCreate(): void {
    this.editing.set(null);
    this.createForm.reset({ userName: '', role: 'Mentor' });
    this.creating.set(true);
    this.clearNotices();
    setTimeout(() => document.getElementById('new-userName')?.focus());
  }

  create(): void {
    this.createForm.markAllAsTouched();
    if (this.createForm.invalid) {
      return;
    }
    this.saving.set(true);
    this.clearNotices();
    const { userName, role } = this.createForm.getRawValue();
    this.users.create(userName.trim(), role).subscribe({
      next: (result) => {
        this.showSecret(result);
        this.creating.set(false);
        this.saving.set(false);
        this.reload();
      },
      error: (error: unknown) => this.fail(error)
    });
  }

  startEdit(account: UserAccount): void {
    this.creating.set(false);
    this.editForm.reset({ role: account.role, isActive: account.isActive }, { emitEvent: false });
    this.checked.set(new Set(account.permissions));
    setTimeout(() => document.getElementById('role-' + account.id)?.focus());
    this.editing.set(account);
    this.clearNotices();
  }

  isChecked(permission: Permission): boolean {
    return this.editForm.controls.role.value === 'SuperAdmin' || this.checked().has(permission);
  }

  /** Whether this account's setting differs from what its role gives. */
  differs(permission: Permission): boolean {
    const role = this.editForm.controls.role.value;
    return role !== 'SuperAdmin' && this.rolePermissions(role).includes(permission) !== this.checked().has(permission);
  }

  toggle(permission: Permission, event: Event): void {
    const next = new Set(this.checked());
    if ((event.target as HTMLInputElement).checked) {
      next.add(permission);
    } else {
      next.delete(permission);
    }
    this.checked.set(next);
  }

  save(account: UserAccount): void {
    const { role, isActive } = this.editForm.getRawValue();
    const inRole = this.rolePermissions(role);
    const wanted = this.checked();
    this.saving.set(true);
    this.clearNotices();
    this.users
      .update(account.id, {
        role,
        isActive,
        extraPermissions: role === 'SuperAdmin' ? [] : PERMISSIONS.filter((p) => wanted.has(p) && !inRole.includes(p)),
        removedPermissions: role === 'SuperAdmin' ? [] : inRole.filter((p) => !wanted.has(p))
      })
      .subscribe({
        next: () => {
          this.message.set(this.i18n.t('accounts.saved', { name: account.userName }));
          this.editing.set(null);
          this.saving.set(false);
          this.reload();
        },
        error: (error: unknown) => this.fail(error)
      });
  }

  resetPassword(account: UserAccount): void {
    if (!window.confirm(this.i18n.t('accounts.resetConfirm', { name: account.userName }))) {
      return;
    }
    this.clearNotices();
    this.resetting.set(true);
    this.users.resetPassword(account.id).subscribe({
      next: (result) => {
        this.showSecret(result);
        this.resetting.set(false);
        this.reload();
      },
      error: (error: unknown) => {
        this.resetting.set(false);
        this.fail(error);
      }
    });
  }

  /** The temporary password is shown at the top: bring it into view and move the focus to it. */
  private showSecret(result: UserWithTemporaryPassword): void {
    this.issued.set(result);
    setTimeout(() => {
      const heading = this.secretTitle()?.nativeElement;
      heading?.scrollIntoView({ block: 'center' });
      heading?.focus({ preventScroll: true });
    });
  }

  copy(text: string): void {
    const clipboard = navigator.clipboard as Clipboard | undefined;
    if (!clipboard) {
      this.error.set(this.i18n.t('accounts.copyFailed'));
      return;
    }
    clipboard.writeText(text).then(
      () => this.message.set(this.i18n.t('accounts.copied')),
      () => this.error.set(this.i18n.t('accounts.copyFailed'))
    );
  }

  private fail(error: unknown): void {
    this.error.set(this.i18n.error(error, 'accounts.failed'));
    this.saving.set(false);
  }

  private clearNotices(): void {
    this.message.set('');
    this.error.set('');
  }
}
