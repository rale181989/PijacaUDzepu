import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';

// Strana "Podaci" (SuperAdmin): veličina baze, rast, održavanje (čišćenje, anonimizacija, arhiva)
export interface MaintenanceRun {
  startedAt: string;
  finishedAt?: string;
  manual: boolean;
  summary: string;
  error?: string;
}

export interface RetentionSettings {
  enabled: boolean;
  passwordResetDays: number;
  invitationDays: number;
  courierDeclineDays: number;
  stockAlertDays: number;
  deviceTokenDays: number;
  supportResolvedDays: number;
  anonymizeAfterMonths: number;
  archiveAfterMonths: number;
  maxArchiveMonthsPerRun: number;
}

export interface StorageOverview {
  databaseBytes: number;
  tables: { name: string; bytes: number; rows: number }[];
  ordersByMonth: { year: number; month: number; count: number }[];
  totalOrders: number;
  oldestOrderAt?: string;
  openOrders: number;
  runs: MaintenanceRun[];
  archives: {
    month: string; orderCount: number; completedCount: number; goodsTotal: number; deliveryFees: number; sizeBytes: number; createdAt: string;
    vendors: { vendorId: number; vendorName: string; orders: number; completed: number; goods: number }[];
  }[];
  settings: RetentionSettings;
  archiveEnabled: boolean;
}

@Injectable({ providedIn: 'root' })
export class MaintenanceService {
  private http = inject(HttpClient);
  private apiUrl = `${environment.apiUrl}/maintenance`;

  overview() {
    return this.http.get<StorageOverview>(`${this.apiUrl}/overview`);
  }

  run() {
    return this.http.post<MaintenanceRun>(`${this.apiUrl}/run`, {});
  }
}
