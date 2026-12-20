import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { CreatedDonorLink, DonorDrone, DonorLink } from './models';

/** Donor links: what mentors do with them, and what a donor does with one. */
@Injectable({ providedIn: 'root' })
export class DonorService {
  private readonly http = inject(HttpClient);

  // Mentors (permission donor-links.manage)
  list(droneId: string): Observable<DonorLink[]> {
    return this.http.get<DonorLink[]>(`/api/drones/${droneId}/donor-links`);
  }

  create(droneId: string, passcode: string | null, validDays: number | null): Observable<CreatedDonorLink> {
    return this.http.post<CreatedDonorLink>(`/api/drones/${droneId}/donor-links`, { passcode, validDays });
  }

  renew(id: string, validDays: number | null): Observable<DonorLink> {
    return this.http.post<DonorLink>(`/api/donor-links/${id}/renew`, { validDays });
  }

  revoke(id: string): Observable<DonorLink> {
    return this.http.post<DonorLink>(`/api/donor-links/${id}/revoke`, null);
  }

  changePasscode(id: string, passcode: string): Observable<DonorLink> {
    return this.http.put<DonorLink>(`/api/donor-links/${id}/passcode`, { passcode });
  }

  // Donors (no account: the link's token and the passcode)
  access(token: string, passcode: string): Observable<void> {
    return this.http.post<void>('/api/donor/access', { token, passcode });
  }

  /** The drone of the donor session, but only when that session belongs to the link in the address. */
  drone(token: string): Observable<DonorDrone> {
    return this.http.get<DonorDrone>('/api/donor/drone', { headers: new HttpHeaders({ 'X-Donor-Link': token }) });
  }

  leave(): Observable<void> {
    return this.http.post<void>('/api/donor/logout', null);
  }
}
