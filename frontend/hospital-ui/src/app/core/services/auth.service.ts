import { Injectable } from '@angular/core';
import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { Router } from '@angular/router';
import { API_BASE_URL } from '../constants';

const API_URL = API_BASE_URL + '/auth';
const API_ROOT = API_BASE_URL;

export interface LoginRequest {
  username: string;
  password: string;
  rememberMe?: boolean;
}

export interface LoginResponse {
  success: boolean;
  message: string;
  token: string;
  refreshToken?: string;
  expiration: string;
  userId: number;
  firstName: string;
  lastName: string;
  email: string;
  portals: Portal[];
}

export interface Portal {
  portalId: number;
  portalName: string;
  portalAlias: string;
  isActive: boolean;
}

export interface Facility {
  facilityId: number;
  portalId: number;
  facilityName: string;
  facilityCode: string;
  addressLine1?: string;
  addressLine2?: string;
  city?: string;
  state?: string;
  postalCode?: string;
  phone?: string;
  isActive: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private currentUserSubject = new BehaviorSubject<any>(null);
  currentUser$ = this.currentUserSubject.asObservable();

  constructor(private http: HttpClient, private router: Router) {}

  login(request: LoginRequest): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${API_URL}/login`, request).pipe(
      tap(response => {
        if (response.success && response.token) {
          localStorage.setItem('token', response.token);
          localStorage.setItem('userId', response.userId.toString());
          localStorage.setItem('currentUser', JSON.stringify({
            userId: response.userId,
            username: request.username,
            firstName: response.firstName,
            lastName: response.lastName,
            email: response.email
          }));
          localStorage.removeItem('portalId');
          localStorage.removeItem('portalName');
          localStorage.removeItem('facilityId');
          this.currentUserSubject.next({
            userId: response.userId,
            username: request.username,
            firstName: response.firstName,
            lastName: response.lastName,
            email: response.email,
            portals: response.portals,
            token: response.token
          });
        }
      })
    );
  }

  getPortals(): Observable<Portal[]> {
    return this.http.get<Portal[]>(`${API_URL}/portals`, {
      headers: this.authorizationHeaders()
    });
  }

  getFacilities(portalId: number): Observable<Facility[]> {
    const params = new HttpParams().set('portalId', portalId);
    return this.http.get<Facility[]>(`${API_ROOT}/facilities`, { params,
      headers: this.authorizationHeaders()
    });
  }

  logout(): void {
    const clearSession = () => {
      localStorage.removeItem('token');
      localStorage.removeItem('userId');
      localStorage.removeItem('portalId');
      localStorage.removeItem('portalName');
      localStorage.removeItem('facilityId');
      localStorage.removeItem('currentUser');
      this.currentUserSubject.next(null);
      this.router.navigate(['/login']);
    };

    this.http.post(`${API_URL}/logout`, {}, {
      headers: this.authorizationHeaders()
    }).subscribe({ next: clearSession, error: clearSession });
  }

  isAuthenticated(): boolean {
    return !!localStorage.getItem('token');
  }

  getToken(): string | null {
    return localStorage.getItem('token');
  }

  getCurrentUser(): any {
    const user = localStorage.getItem('currentUser');
    return {
      ...(user ? JSON.parse(user) as Record<string, unknown> : {}),
      userId: localStorage.getItem('userId'),
      token: localStorage.getItem('token')
    };
  }

  hasPermission(resource: string, action: string, portalId?: number): boolean {
    const targetResource = this.normalizePermissionResource(resource);
    return this.getPermissionClaims().some(permission => {
      const parts = permission.split(':');
      if (parts.length === 3 && parts[0].toLowerCase() === 'global') {
        return this.normalizePermissionResource(parts[1]) === targetResource
          && parts[2].toLowerCase() === action.toLowerCase();
      }

      return parts.length === 4
        && parts[0].toLowerCase() === 'portal'
        && portalId !== undefined
        && Number(parts[1]) === portalId
        && this.normalizePermissionResource(parts[2]) === targetResource
        && parts[3].toLowerCase() === action.toLowerCase();
    });
  }

  selectFacility(portalId: number, facilityId: number): Observable<any> {
    return this.http.post(`${API_URL}/select-facility`, { portalId, facilityId }, {
      headers: this.authorizationHeaders()
    }).pipe(tap(() => localStorage.setItem('facilityId', facilityId.toString())));
  }

  selectPortal(portalId: number, portalName?: string): void {
    localStorage.setItem('portalId', portalId.toString());
    if (portalName) localStorage.setItem('portalName', portalName);
    localStorage.removeItem('facilityId');
  }

  private authorizationHeaders(): HttpHeaders {
    const token = localStorage.getItem('token');
    return token ? new HttpHeaders({ Authorization: `Bearer ${token}` }) : new HttpHeaders();
  }

  private getPermissionClaims(): string[] {
    const payload = localStorage.getItem('token')?.split('.')[1];
    if (!payload) return [];

    try {
      const base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
      const decoded = JSON.parse(atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='))) as {
        permission?: string | string[];
      };
      const permission = decoded.permission;
      return Array.isArray(permission)
        ? permission.filter((value): value is string => typeof value === 'string')
        : typeof permission === 'string' ? [permission] : [];
    } catch {
      return [];
    }
  }

  private normalizePermissionResource(resource: string): string {
    const normalized = resource.replace(/[_-]/g, '').toLowerCase();
    const aliases: Record<string, string> = {
      users: 'user',
      facilities: 'facility',
      portals: 'portal',
      specialties: 'specialty',
      userfacilities: 'userfacility',
      userspecialties: 'userspecialty',
      userroles: 'userrole',
      doctors: 'providers'
    };
    return aliases[normalized] ?? normalized;
  }
}