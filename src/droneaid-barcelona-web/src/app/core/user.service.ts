import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { RoleInfo, UserAccount, UserUpdate, UserWithTemporaryPassword } from './models';

/** Accounts, roles and permissions (the API allows these calls only to people who may manage accounts). */
@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/users';

  list(): Observable<UserAccount[]> {
    return this.http.get<UserAccount[]>(this.base);
  }

  roles(): Observable<RoleInfo[]> {
    return this.http.get<RoleInfo[]>(`${this.base}/roles`);
  }

  create(userName: string, role: string): Observable<UserWithTemporaryPassword> {
    return this.http.post<UserWithTemporaryPassword>(this.base, { userName, role });
  }

  update(id: string, update: UserUpdate): Observable<UserAccount> {
    return this.http.put<UserAccount>(`${this.base}/${id}`, update);
  }

  resetPassword(id: string): Observable<UserWithTemporaryPassword> {
    return this.http.post<UserWithTemporaryPassword>(`${this.base}/${id}/reset-password`, null);
  }
}
