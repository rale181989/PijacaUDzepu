import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, map, tap } from 'rxjs';
import { GuestOrdersService } from './guest-orders.service';
import { environment } from '../../environments/environment';
import { AcceptInvitationDto, AuthResponse, CreateVendorAdminDto, InviteVendorDto, LoginDto, RegisterDto, UpdateProfileDto, User } from '../models/user.model';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private guestOrders = inject(GuestOrdersService);

  private baseUrl = environment.apiUrl + '/auth';
  private currentUserSource = new BehaviorSubject<User | null>(null);
  currentUser$ = this.currentUserSource.asObservable();

  constructor() {
    this.loadStoredUser();
  }

  get currentUser(): User | null {
    return this.currentUserSource.value;
  }

  get isLoggedIn(): boolean {
    return !!this.currentUser;
  }

  get token(): string | null {
    return localStorage.getItem('token');
  }

  hasRole(role: string): boolean {
    return this.currentUser?.roles?.includes(role) ?? false;
  }

  // Prodavac i kurir ne kupuju i ne vide kupčev deo aplikacije
  get isStaff(): boolean {
    return this.hasRole('VendorAdmin') || this.hasRole('Courier');
  }

  // Početna strana za prodavca (porudžbine) i kurira (dostave), ista kao posle prijave
  get staffHome(): string {
    return this.hasRole('VendorAdmin') ? '/vendor-orders' : '/courier-orders';
  }

  login(dto: LoginDto) {
    return this.http.post<AuthResponse>(`${this.baseUrl}/login`, dto).pipe(
      tap(res => this.setAuth(res))
    );
  }

  register(dto: RegisterDto) {
    return this.http.post<AuthResponse>(`${this.baseUrl}/register`, dto).pipe(
      tap(res => this.setAuth(res))
    );
  }

  createVendorAdmin(dto: CreateVendorAdminDto) {
    return this.http.post<User>(`${this.baseUrl}/create-vendor-admin`, dto);
  }

  inviteVendor(dto: InviteVendorDto) {
    return this.http.post<{ message: string }>(`${this.baseUrl}/invite-vendor`, dto);
  }

  acceptInvitation(dto: AcceptInvitationDto) {
    return this.http.post<AuthResponse>(`${this.baseUrl}/accept-invitation`, dto).pipe(
      tap(res => this.setAuth(res))
    );
  }

  updateProfile(dto: UpdateProfileDto) {
    return this.http.put<User>(`${this.baseUrl}/profile`, dto).pipe(
      tap(user => {
        localStorage.setItem('user', JSON.stringify(user));
        this.currentUserSource.next(user);
      })
    );
  }

  // Promena lozinke poništava stare tokene (i na drugim uređajima); ovaj uređaj dobija nov i ostaje prijavljen
  changePassword(currentPassword: string, newPassword: string) {
    return this.http.put<{ message: string; token?: string }>(`${this.baseUrl}/change-password`, { currentPassword, newPassword })
      .pipe(tap(res => { if (res.token) localStorage.setItem('token', res.token); }));
  }

  forgotPassword(login: string) {
    return this.http.post<{ message: string }>(`${this.baseUrl}/forgot-password`, { login });
  }

  resetPassword(token: string, newPassword: string) {
    return this.http.post<{ message: string }>(`${this.baseUrl}/reset-password`, { token, newPassword });
  }

  deleteAccount(password: string) {
    return this.http.post<{ message: string }>(`${this.baseUrl}/delete-account`, { password });
  }

  loadCurrentUser() {
    return this.http.get<User>(`${this.baseUrl}/me`).pipe(
      tap(user => {
        localStorage.setItem('user', JSON.stringify(user));
        this.currentUserSource.next(user);
      })
    );
  }

  logout() {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    this.currentUserSource.next(null);
  }

  private setAuth(res: AuthResponse) {
    localStorage.setItem('token', res.token);
    localStorage.setItem('user', JSON.stringify(res.user));
    this.currentUserSource.next(res.user);
    this.claimGuestOrders(res.user);
  }

  // Kupac je ranije poručivao kao gost sa ovog uređaja: te porudžbine prelaze na njegov nalog
  // (vide se u "Moje porudžbine"), a uređaj više ne pamti kodove za praćenje
  private claimGuestOrders(user: User) {
    const codes = this.guestOrders.codes;
    if (!user.roles?.includes('Customer') || codes.length === 0) return;
    this.http.post<{ claimed: number }>(`${environment.apiUrl}/orders/claim`, { trackingCodes: codes }).subscribe({
      next: () => this.guestOrders.clear(),
      error: () => {}
    });
  }

  private loadStoredUser() {
    try {
      const userJson = localStorage.getItem('user');
      if (userJson) {
        this.currentUserSource.next(JSON.parse(userJson));
      }
    } catch {
      this.logout();
    }
  }
}
