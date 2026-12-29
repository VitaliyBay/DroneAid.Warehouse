import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, startWith, Subject, switchMap, tap } from 'rxjs';

import { OrderList, OrderListItem, OrderUnit } from '../core/models';
import { OrderListService } from '../core/order-list.service';
import { I18nService } from '../i18n/i18n.service';

const UNIT_KEYS: Record<OrderUnit, string> = {
  Piece: 'orderList.pieces',
  Pack: 'orderList.packs',
  Kit: 'orderList.kits'
};

/** The parts to buy for the drones in To order, to print or save as a PDF (docs/features/order-list.md). */
@Component({
  selector: 'app-order-list',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="crumbs no-print"><a routerLink="/drones">← {{ i18n.t('detail.allDrones') }}</a></div>
    <div class="page-head">
      <div>
        <h1>{{ i18n.t('orderList.title') }}</h1>
        <p class="page-sub no-print">{{ i18n.t('orderList.intro') }}</p>
      </div>
      @if (list()?.items?.length) {
        <button type="button" class="da-btn da-btn-accent no-print" [disabled]="loading() || failed()" (click)="print()">
          {{ i18n.t('orderList.print') }}
        </button>
      }
    </div>

    @if (failed()) {
      <div class="scan-notice no-print">
        <span class="da-error" role="alert">{{ i18n.t('orderList.loadError') }}</span>
        <button type="button" class="da-btn da-btn-secondary da-btn-small" (click)="reload()">{{ i18n.t('orderList.retry') }}</button>
      </div>
    }

    @if (list(); as l) {
      @if (!l.drones.length) {
        <div class="da-empty">
          <h2>{{ i18n.t('orderList.emptyTitle') }}</h2>
          <p>{{ i18n.t('orderList.emptyText') }}</p>
        </div>
      } @else {
        <div class="order-cols">
          <section class="da-card no-print" aria-labelledby="order-drones-title">
            <h2 id="order-drones-title">{{ i18n.t('orderList.drones') }}</h2>
            <p class="da-hint">{{ i18n.t('orderList.untickHint') }}</p>
            <ul class="order-drones">
              @for (drone of l.drones; track drone.id) {
                <li>
                  <label class="check">
                    <input type="checkbox" [checked]="!excluded().has(drone.id)" (change)="toggle(drone.id)" />
                    <span>
                      <b>{{ drone.code }}</b>{{ drone.nickname ? ' · ' + drone.nickname : '' }}
                      <small class="da-hint">{{ i18n.t('type.' + drone.type) }} · {{ i18n.t('orderList.added', { when: i18n.date(drone.createdAtUtc) }) }}</small>
                    </span>
                  </label>
                </li>
              }
            </ul>
          </section>

          @if (!failed()) {
            <section class="da-card order-parts" aria-labelledby="order-parts-title" [attr.aria-busy]="loading()">
              <h2 id="order-parts-title">{{ i18n.t('orderList.parts') }}</h2>
              <p class="print-only">{{ i18n.dateTime(l.generatedAtUtc) }}</p>
              <p role="status" data-testid="order-count">
                {{ i18n.plural('list.count', l.digitalCount + l.analogCount) }}:
                {{ i18n.t('type.Digital') }} – {{ l.digitalCount }}, {{ i18n.t('type.Analog') }} – {{ l.analogCount }}
              </p>
              <p class="print-only" data-testid="order-codes">{{ includedCodes() }}</p>
              @if (withoutComponents(); as codes) {
                <p class="warn-note" data-testid="order-warning">⚠ {{ i18n.t('orderList.withoutComponents', { codes }) }}</p>
              }
              @if (l.items.length) {
                <table class="order-table">
                  <thead>
                    <tr>
                      <th class="print-only" scope="col">✓</th>
                      <th scope="col">{{ i18n.t('orderList.part') }}</th>
                      <th scope="col" class="order-quantity">{{ i18n.t('orderList.quantity') }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (item of l.items; track $index) {
                      <tr>
                        <td class="print-only"><span class="tick-box"></span></td>
                        <td>
                          <b>{{ item.name }}</b>
                          <small [class.warn-note]="!item.model">{{ item.model ?? i18n.t('orderList.noModel') }}</small>
                          @if (item.unit === 'Kit') {
                            @for (part of item.parts; track $index) {
                              <small>{{ part.quantity }} × {{ part.name }}: {{ part.model }}</small>
                            }
                          }
                        </td>
                        <td class="order-quantity">
                          <b>{{ quantity(item) }}</b>
                          @if (item.unit === 'Pack') {
                            <small>{{ i18n.t('orderList.needed', { pieces: i18n.plural('orderList.pieces', item.parts[0].quantity) }) }}</small>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              } @else {
                <p class="da-hint">{{ i18n.t('orderList.nothing') }}</p>
              }
            </section>
          }
        </div>
      }
    } @else if (loading()) {
      <p class="da-hint">{{ i18n.t('common.loading') }}</p>
    }
  `
})
export class OrderListComponent {
  private readonly service = inject(OrderListService);
  readonly i18n = inject(I18nService);

  readonly list = signal<OrderList | null>(null);
  readonly excluded = signal<ReadonlySet<string>>(new Set());
  readonly loading = signal(true);
  readonly failed = signal(false);

  readonly includedCodes = computed(() => this.codes((drone) => drone.included));
  /** Ticked drones that add nothing to the list, or an empty text. */
  readonly withoutComponents = computed(() => this.codes((drone) => drone.included && !drone.hasComponents));

  private readonly reload$ = new Subject<void>();

  constructor() {
    this.reload$
      .pipe(
        startWith(undefined),
        tap(() => this.loading.set(true)),
        // A newer choice of drones cancels the answer to an older one.
        switchMap(() => this.service.get([...this.excluded()]).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(inject(DestroyRef))
      )
      .subscribe((list) => {
        // After a failure the old totals no longer match the ticks, so they are hidden rather than shown as current.
        this.failed.set(!list);
        if (list) {
          this.list.set(list);
        }
        this.loading.set(false);
      });
  }

  toggle(droneId: string): void {
    const excluded = new Set(this.excluded());
    if (!excluded.delete(droneId)) {
      excluded.add(droneId);
    }
    this.excluded.set(excluded);
    this.reload();
  }

  reload(): void {
    this.reload$.next();
  }

  quantity(item: OrderListItem): string {
    return this.i18n.plural(UNIT_KEYS[item.unit], item.quantity);
  }

  print(): void {
    window.print();
  }

  private codes(filter: (drone: OrderList['drones'][number]) => boolean): string {
    return (this.list()?.drones ?? []).filter(filter).map((drone) => drone.code).join(', ');
  }
}
