import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent implements OnInit {
  dashboardData = {
    totalPatients: 0,
    totalProviders: 0,
    totalAppointments: 0,
    todaysAppointments: 0,
    totalEncounters: 0,
    pendingLabs: 0,
    outstandingBalance: 0
  };
  loading = true;
  error = '';

  constructor(
    private readonly http: HttpClient,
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
    this.http.get<typeof this.dashboardData>('http://localhost:5080/api/dashboard', { params }).subscribe({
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
}