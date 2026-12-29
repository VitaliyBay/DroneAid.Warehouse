import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { OrderList } from './models';

@Injectable({ providedIn: 'root' })
export class OrderListService {
  private readonly http = inject(HttpClient);

  /** What to buy for the drones in To order, without the excluded ones. The API does the counting. */
  get(excludedDroneIds: string[] = []): Observable<OrderList> {
    let params = new HttpParams();
    for (const id of excludedDroneIds) {
      params = params.append('excluded', id);
    }
    return this.http.get<OrderList>('/api/order-list', { params });
  }
}
