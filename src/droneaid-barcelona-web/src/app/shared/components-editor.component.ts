import { Component, inject, input, OnInit, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';

import { DroneService } from '../core/drone.service';
import { ComponentCatalogEntry, ComponentInput } from '../core/models';
import { I18nService } from '../i18n/i18n.service';

export type ComponentGroup = FormGroup<{
  name: FormControl<string>;
  detail: FormControl<string>;
  quantity: FormControl<number>;
}>;

export function buildComponentGroup(item?: Partial<ComponentInput>): ComponentGroup {
  return new FormGroup({
    name: new FormControl(item?.name ?? '', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(200)]
    }),
    detail: new FormControl(item?.detail ?? '', {
      nonNullable: true,
      validators: [Validators.maxLength(500)]
    }),
    quantity: new FormControl(item?.quantity ?? 1, {
      nonNullable: true,
      validators: [Validators.required, Validators.min(1), Validators.pattern(/^\d+$/)]
    })
  });
}

export function setComponents(array: FormArray<ComponentGroup>, items: Partial<ComponentInput>[]): void {
  array.clear();
  items.forEach((item) => array.push(buildComponentGroup(item)));
}

export function readComponents(array: FormArray<ComponentGroup>): ComponentInput[] {
  return array.getRawValue().map((item) => ({
    name: item.name.trim(),
    detail: item.detail.trim() || null,
    quantity: Number(item.quantity)
  }));
}

@Component({
  selector: 'app-components-editor',
  imports: [ReactiveFormsModule],
  template: `
    <div class="editor-rows">
      @for (row of rows().controls; track row; let i = $index) {
        <div class="editor-row" [formGroup]="row">
          <div class="da-field">
            <label class="da-visually-hidden" [for]="'cn-' + i">{{ i18n.t('editor.name') }}</label>
            @if (isCustom(row)) {
              <input
                class="da-input"
                [id]="'cn-' + i"
                formControlName="name"
                [placeholder]="i18n.t('editor.namePlaceholder')"
                [attr.aria-invalid]="row.controls.name.invalid && row.controls.name.touched"
              />
              <button type="button" class="da-btn da-btn-ghost da-btn-small pick-list" (click)="useList(row)">
                {{ i18n.t('editor.pickFromList') }}
              </button>
            } @else {
              <select
                class="da-select"
                [id]="'cn-' + i"
                (change)="pick(row, $event)"
                [attr.aria-invalid]="row.controls.name.invalid && row.controls.name.touched"
              >
                <option value="" [selected]="!row.controls.name.value" disabled>{{ i18n.t('editor.chooseName') }}</option>
                @for (name of optionsFor(row); track name) {
                  <option [value]="name" [selected]="name === row.controls.name.value">{{ name }}</option>
                }
                <option [value]="otherValue">{{ i18n.t('editor.otherName') }}</option>
              </select>
            }
          </div>
          <div class="da-field">
            <label class="da-visually-hidden" [for]="'cd-' + i">{{ i18n.t('editor.detail') }}</label>
            @if (isCustomDetail(row)) {
              <input
                class="da-input"
                [id]="'cd-' + i"
                formControlName="detail"
                [placeholder]="i18n.t('editor.detailPlaceholder')"
              />
              <button type="button" class="da-btn da-btn-ghost da-btn-small pick-list" (click)="useDetailList(row)">
                {{ i18n.t('editor.pickFromList') }}
              </button>
            } @else {
              <select class="da-select" [id]="'cd-' + i" (change)="pickDetail(row, $event)">
                <option value="" [selected]="!row.controls.detail.value">{{ i18n.t('editor.noDetail') }}</option>
                @for (model of modelsFor(row); track model) {
                  <option [value]="model" [selected]="model === row.controls.detail.value">{{ model }}</option>
                }
                <option [value]="otherValue">{{ i18n.t('editor.otherDetail') }}</option>
              </select>
            }
          </div>
          <div class="da-field qty">
            <label class="da-visually-hidden" [for]="'cq-' + i">{{ i18n.t('editor.quantity') }}</label>
            <input
              class="da-input"
              [id]="'cq-' + i"
              type="number"
              min="1"
              step="1"
              inputmode="numeric"
              formControlName="quantity"
              [attr.aria-invalid]="row.controls.quantity.invalid"
            />
          </div>
          <button
            type="button"
            class="da-btn da-btn-ghost da-btn-small"
            (click)="remove(i)"
            [attr.aria-label]="i18n.t('editor.remove', { n: i + 1 })"
          >
            {{ i18n.t('common.remove') }}
          </button>
        </div>
      } @empty {
        <p class="da-hint">{{ i18n.t('editor.empty') }}</p>
      }
    </div>
    <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="add()">
      ＋ {{ i18n.t('editor.add') }}
    </button>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .editor-row {
      align-items: start;
      display: grid;
      gap: 0 var(--da-space-2);
      grid-template-columns: minmax(0, 2fr) minmax(0, 2fr) 5rem auto;
    }

    .editor-row .da-field {
      margin-bottom: var(--da-space-2);
    }

    .editor-row button {
      margin-top: 0.25rem;
    }

    .pick-list {
      margin-top: 0.25rem;
    }

    .editor-rows {
      margin-bottom: var(--da-space-3);
    }

    @media (max-width: 39.99rem) {
      .editor-row {
        border-bottom: 1px solid var(--da-border);
        grid-template-columns: 1fr 5rem;
        margin-bottom: var(--da-space-3);
        padding-bottom: var(--da-space-2);
      }

      .editor-row .da-field:nth-child(2) {
        grid-column: 1 / -1;
        grid-row: 2;
      }

      .editor-row button {
        grid-column: 1 / -1;
        justify-self: start;
        margin-top: 0;
      }
    }
  `
})
export class ComponentsEditorComponent implements OnInit {
  private readonly service = inject(DroneService);
  readonly i18n = inject(I18nService);
  readonly rows = input.required<FormArray<ComponentGroup>>();
  readonly otherValue = '__other__';

  /** Names and models offered in the drop-downs; they come from the API so the catalog has a single source. */
  readonly catalog = signal<ComponentCatalogEntry[]>([]);
  private readonly custom = new WeakSet<ComponentGroup>();
  private readonly customDetail = new WeakSet<ComponentGroup>();

  names(): string[] {
    return this.catalog().map((entry) => entry.name);
  }

  ngOnInit(): void {
    this.service.componentCatalog().subscribe({
      next: (catalog) => this.catalog.set(catalog),
      error: () => undefined
    });
  }

  /** The models or notes known for the row's component name. */
  modelsFor(row: ComponentGroup): string[] {
    return this.modelsOf(row.controls.name.value);
  }

  private modelsOf(name: string): string[] {
    const key = name.trim().toLowerCase();
    return this.catalog().find((entry) => entry.name.toLowerCase() === key)?.models ?? [];
  }

  /** A row types its own model or note when the user asked for it, or when its text is not in the list. */
  isCustomDetail(row: ComponentGroup): boolean {
    const detail = row.controls.detail.value;
    if (this.customDetail.has(row)) {
      return true;
    }
    return !!detail && this.catalog().length > 0 && !this.modelsFor(row).some((model) => model.toLowerCase() === detail.toLowerCase());
  }

  pickDetail(row: ComponentGroup, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === this.otherValue) {
      this.customDetail.add(row);
      row.controls.detail.setValue('');
    } else {
      row.controls.detail.setValue(value);
    }
    row.controls.detail.markAsDirty();
  }

  useDetailList(row: ComponentGroup): void {
    this.customDetail.delete(row);
    row.controls.detail.setValue('');
  }

  /** A row types its own name when the user asked for it, or when its name is not in the list. */
  isCustom(row: ComponentGroup): boolean {
    const name = row.controls.name.value;
    return this.custom.has(row) || (!!name && !this.names().some((item) => item.toLowerCase() === name.toLowerCase()) && this.names().length > 0);
  }

  /** The list, plus the row's own name when it is not in it yet. */
  optionsFor(row: ComponentGroup): string[] {
    const name = row.controls.name.value;
    return name && !this.names().some((item) => item === name) ? [...this.names(), name] : this.names();
  }

  pick(row: ComponentGroup, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === this.otherValue) {
      this.custom.add(row);
      row.controls.name.setValue('');
    } else {
      // A model of the old component does not fit the new one: clear it, but keep text the user typed.
      if (this.modelsFor(row).includes(row.controls.detail.value)) {
        row.controls.detail.setValue('');
      }
      row.controls.name.setValue(value);
    }
    row.controls.name.markAsDirty();
  }

  useList(row: ComponentGroup): void {
    this.custom.delete(row);
    row.controls.name.setValue('');
  }

  add(): void {
    this.rows().push(buildComponentGroup());
  }

  remove(index: number): void {
    this.rows().removeAt(index);
  }
}
