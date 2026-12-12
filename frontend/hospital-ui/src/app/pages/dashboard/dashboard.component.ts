import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Router } from '@angular/router';
import { API_BASE_URL } from '../../core/constants';

interface DashboardData {
  totalPatients: number | null;
  totalProviders: number | null;
  totalAppointments: number | null;
  todaysAppointments: number | null;
  totalEncounters: number | null;
  pendingLabs: number | null;
  outstandingBalance: number | null;
}

type DashboardMetricKey = keyof DashboardData;

interface DashboardMetric {
  key: DashboardMetricKey;
  label: string;
  value: number;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent implements OnInit {
  dashboardData: DashboardData = {
    totalPatients: null,
    totalProviders: null,
    totalAppointments: null,
    todaysAppointments: null,
    totalEncounters: null,
    pendingLabs: null,
    outstandingBalance: null
  };
  loading = true;
  error = '';
  selectedMetric: DashboardMetricKey | null = null;
  private readonly metricRoutes: Record<DashboardMetricKey, string> = {
    totalPatients: '/patients',
    totalProviders: '/providers',
    totalAppointments: '/appointments',
    todaysAppointments: '/appointments',
    totalEncounters: '/encounters',
    pendingLabs: '/labs',
    outstandingBalance: '/bills'
  };
  private readonly metricDescriptions: Record<DashboardMetricKey, string> = {
    totalPatients: 'Active patient records in the selected facility.',
    totalProviders: 'Active providers in the selected facility.',
    totalAppointments: 'Appointments recorded for the selected facility.',
    todaysAppointments: 'Appointments scheduled for today.',
    totalEncounters: 'Encounters recorded for the selected facility.',
    pendingLabs: 'Laboratory orders and collections awaiting follow-up.',
    outstandingBalance: 'Unpaid and partially paid bills for the selected facility.'
  };

  constructor(
    private readonly http: HttpClient,
    private readonly router: Router,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadDashboardData();
  }

  loadDashboardData(): void {
    const portalId = localStorage.getItem('portalId');
    const facilityId = localStorage.getItem('facilityId');
    let params = new HttpParams();
    if (portalId) params = params.set('portalId', portalId);
    if (facilityId) params = params.set('facilityId', facilityId);

    this.loading = true;
    this.error = '';
    this.http.get<DashboardData>(`${API_BASE_URL}/dashboard`, { params }).subscribe({
      next: data => {
        this.dashboardData = data;
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: error => {
        this.error = error.status === 403
          ? 'Your account does not have permission to view this dashboard.'
          : error.status === 401
            ? 'Your session has expired. Please sign in again.'
            : 'Could not load dashboard data for this facility.';
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  activityMetrics(): DashboardMetric[] {
    const metrics: DashboardMetric[] = [
      { key: 'totalPatients', label: 'Patients', value: this.dashboardData.totalPatients ?? 0 },
      { key: 'totalProviders', label: 'Providers', value: this.dashboardData.totalProviders ?? 0 },
      { key: 'totalAppointments', label: 'Appointments', value: this.dashboardData.totalAppointments ?? 0 },
      { key: 'todaysAppointments', label: "Today's appointments", value: this.dashboardData.todaysAppointments ?? 0 },
      { key: 'totalEncounters', label: 'Encounters', value: this.dashboardData.totalEncounters ?? 0 },
      { key: 'pendingLabs', label: 'Pending laboratory', value: this.dashboardData.pendingLabs ?? 0 }
    ];
    return metrics.filter(metric => this.dashboardData[metric.key] !== null);
  }

  chartWidth(value: number): number {
    const largestValue = Math.max(1, ...this.activityMetrics().map(metric => metric.value));
    return Math.max(value > 0 ? 4 : 0, (value / largestValue) * 100);
  }

  openMetric(metric: DashboardMetricKey): void {
    this.selectedMetric = metric;
  }

  closeMetric(): void {
    this.selectedMetric = null;
  }

  metricDescription(metric: DashboardMetricKey): string {
    return this.metricDescriptions[metric];
  }

  openMetricRecords(): void {
    if (!this.selectedMetric) return;
    this.router.navigate([this.metricRoutes[this.selectedMetric]]);
    this.closeMetric();
  }

  metricValue(metric: DashboardMetricKey): string {
    const value = this.dashboardData[metric];
    if (value === null) return '-';
    return metric === 'outstandingBalance'
      ? value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
      : value.toLocaleString();
  }
}