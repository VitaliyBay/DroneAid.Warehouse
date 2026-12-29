import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { OrderList } from '../core/models';
import { OrderListComponent } from './order-list.component';

const drone = (id: string, included = true, hasComponents = true): OrderList['drones'][number] => ({
  id,
  code: `CODE-${id}`,
  nickname: null,
  type: 'Digital',
  createdAtUtc: '2026-12-29T10:00:00Z',
  included,
  hasComponents
});

const list = (change: Partial<OrderList> = {}): OrderList => ({
  generatedAtUtc: '2026-12-29T10:00:00Z',
  analogCount: 0,
  digitalCount: 2,
  drones: [drone('1'), drone('2')],
  items: [
    { name: 'Motor', model: '3115 900KV', unit: 'Piece', quantity: 8, parts: [] },
    { name: 'Propeller', model: 'HQProp', unit: 'Pack', quantity: 2, parts: [{ name: 'Propeller', model: 'HQProp', quantity: 5 }] },
    {
      name: 'Stack DIY Kit',
      model: 'SKU 5201',
      unit: 'Kit',
      quantity: 1,
      parts: [{ name: 'Flight controller', model: 'F405', quantity: 1 }]
    },
    { name: 'Battery', model: null, unit: 'Piece', quantity: 1, parts: [] }
  ],
  ...change
});

describe('OrderListComponent', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<OrderListComponent>;
  let root: HTMLElement;

  beforeEach(() => {
    localStorage.setItem('droneaid.language', 'en');
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OrderListComponent);
    root = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  const request = (): TestRequest => http.expectOne((item) => item.url === '/api/order-list');
  const answer = (body: OrderList): void => {
    request().flush(body);
    fixture.detectChanges();
  };
  const printButton = () =>
    [...root.querySelectorAll('button')].find((button) => button.textContent!.includes('Print / save as PDF'));
  const untick = (index: number): void => {
    root.querySelectorAll<HTMLInputElement>('.order-drones input')[index].click();
    fixture.detectChanges();
  };

  it('ticks every drone and shows pieces, packs and kits', () => {
    answer(list());

    expect([...root.querySelectorAll<HTMLInputElement>('.order-drones input')].map((input) => input.checked)).toEqual([true, true]);
    const quantities = [...root.querySelectorAll('tbody .order-quantity')].map((cell) => cell.textContent!.trim());
    expect(quantities[0]).toBe('8 pieces');
    expect(quantities[1]).toContain('2 packs');
    expect(quantities[1]).toContain('5 pieces needed');
    expect(quantities[2]).toBe('1 kit');
    expect(root.querySelector('tbody')!.textContent).toContain('1 × Flight controller: F405');
    expect(root.querySelector('tbody')!.textContent).toContain('No model chosen');
  });

  it('asks the API again without an unticked drone, and with it when it is ticked again', () => {
    answer(list());

    untick(1);
    expect(printButton()!.disabled).toBe(true);
    const without = request();
    expect(without.request.params.getAll('excluded')).toEqual(['2']);
    without.flush(list({ drones: [drone('1'), drone('2', false)], digitalCount: 1 }));
    fixture.detectChanges();
    expect(root.querySelector('[data-testid=order-codes]')!.textContent).toBe('CODE-1');
    expect(printButton()!.disabled).toBe(false);

    untick(1);
    const withIt = request();
    expect(withIt.request.params.has('excluded')).toBe(false);
    withIt.flush(list());
  });

  it('names the ticked drones without components', () => {
    answer(list({ drones: [drone('1'), drone('2', true, false), drone('3', false, false)] }));

    const warning = root.querySelector('[data-testid=order-warning]')!.textContent;
    expect(warning).toContain('CODE-2');
    expect(warning).not.toContain('CODE-3');
  });

  it('hides totals that no longer match the ticks when loading fails, and can try again', () => {
    answer(list());
    untick(0);
    request().flush(null, { status: 500, statusText: 'Error' });
    fixture.detectChanges();

    expect(root.querySelector('[role=alert]')).not.toBeNull();
    expect(root.querySelector('.order-table')).toBeNull();
    expect(printButton()!.disabled).toBe(true);

    [...root.querySelectorAll('button')].find((button) => button.textContent!.includes('Try again'))!.click();
    answer(list());
    expect(root.querySelector('[role=alert]')).toBeNull();
    expect(root.querySelector('.order-table')).not.toBeNull();
  });

  it('says that there is nothing to order and offers no print', () => {
    answer(list({ drones: [], items: [], digitalCount: 0 }));

    expect(root.querySelector('.da-empty')!.textContent).toContain('No drones to order');
    expect(printButton()).toBeUndefined();
  });

  it('opens the print dialog of the browser', () => {
    const print = spyOn(window, 'print');
    answer(list());

    printButton()!.click();

    expect(print).toHaveBeenCalledTimes(1);
  });
});
