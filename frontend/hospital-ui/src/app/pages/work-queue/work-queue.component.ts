import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface WorkRequest {
  requestId: number;
  portalId: number;
  facilityId: number;
  patientId: number;
  patientName: string;
  providerId: number | null;
  providerName: string | null;
  requestName: string;
  details: string | null;
  status: string;
  requestedByUserId: number;
  createdOn: string;
}

interface WorkRequestOption {
  id: number;
  label: string;
}

interface WorkRequestOptions {
  patients: WorkRequestOption[];
  providers: WorkRequestOption[];
}

@Component({
  selector: 'app-work-queue',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <section class="queue-page">
      <header class="queue-header">
        <div>
          <p>CLINICAL OPERATIONS</p>
          <h1>{{ title }}</h1>
          <span>Review and process requests for the selected facility.</span>
        </div>
        <button type="button" class="secondary" (click)="load()" [disabled]="loading">Refresh</button>
      </header>

      <div *ngIf="message" class="notice success" role="status">{{ message }}</div>
      <div *ngIf="error" class="notice error" role="alert">{{ error }}</div>

      <form *ngIf="canCreate" class="request-form" (ngSubmit)="create()">
        <h2>Send a request</h2>
        <div class="form-grid">
          <label>
            Patient
            <select name="patientId" [(ngModel)]="form.patientId" required [disabled]="optionsLoading">
              <option [ngValue]="null">
                {{ optionsLoading ? 'Loading patients...' : patientOptions.length ? 'Select a patient' : 'No active patients found in this portal' }}
              </option>
              <option *ngFor="let patient of patientOptions" [ngValue]="patient.id">{{ patient.label }}</option>
            </select>
          </label>
          <label>
            Provider (optional)
            <select name="providerId" [(ngModel)]="form.providerId" [disabled]="optionsLoading">
              <option [ngValue]="null">{{ optionsLoading ? 'Loading providers...' : 'No provider' }}</option>
              <option *ngFor="let provider of providerOptions" [ngValue]="provider.id">{{ provider.label }}</option>
            </select>
          </label>
          <label class="wide">
            {{ requestLabel }}
            <input type="text" name="requestName" [(ngModel)]="form.requestName" maxlength="200" required>
          </label>
          <label class="wide">
            Details
            <textarea name="details" [(ngModel)]="form.details" maxlength="4000" rows="3"></textarea>
          </label>
        </div>
        <button class="primary" type="submit" [disabled]="saving || optionsLoading || !patientOptions.length">
          {{ saving ? 'Sending...' : 'Send request' }}
        </button>
      </form>

      <div class="queue-panel">
        <div class="queue-toolbar">
          <h2>{{ title }} requests</h2>
          <form (ngSubmit)="load()">
            <input type="search" name="search" [(ngModel)]="searchTerm" placeholder="Search queue">
            <button type="submit" class="secondary">Search</button>
          </form>
        </div>

        <p *ngIf="loading" class="muted" role="status">Loading requests...</p>
        <p *ngIf="!loading && !requests.length" class="muted">No requests found.</p>
        <div class="table-wrap" *ngIf="!loading && requests.length">
          <table>
            <thead>
              <tr>
                <th>ID</th><th>Patient</th><th>Provider</th><th>{{ requestLabel }}</th>
                <th>Details</th><th>Status</th><th>Requested</th><th *ngIf="canUpdate">Actions</th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let request of requests">
                <td>{{ request.requestId }}</td>
                <td>{{ request.patientName || ('Patient #' + request.patientId) }}</td>
                <td>{{ request.providerName || '—' }}</td>
                <td>{{ request.requestName }}</td>
                <td>{{ request.details || '—' }}</td>
                <td><span class="status" [attr.data-status]="request.status.toLowerCase()">{{ request.status }}</span></td>
                <td>{{ request.createdOn | date:'short' }}</td>
                <td class="actions" *ngIf="canUpdate">
                  <ng-container *ngIf="request.status === 'Requested'">
                    <button type="button" (click)="updateStatus(request, 'Approved')">Approve</button>
                    <button type="button" class="danger" (click)="updateStatus(request, 'Rejected')">Reject</button>
                  </ng-container>
                  <button
                    *ngIf="request.status === 'Approved'"
                    type="button"
                    (click)="updateStatus(request, 'Completed')">Complete</button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
    </section>
  `,
  styles: [`
    :host { display: block; color: #23334a; }
    .queue-header, .queue-toolbar { display: flex; align-items: center; justify-content: space-between; gap: 16px; }
    .queue-header { margin-bottom: 22px; }
    .queue-header p { margin: 0 0 7px; color: #128b98; font-size: 10px; font-weight: 750; letter-spacing: 1.4px; }
    h1 { margin: 0; font-size: 27px; }
    .queue-header span, .muted { color: #78869a; font-size: 13px; }
    .request-form, .queue-panel { margin-bottom: 20px; padding: 22px; border: 1px solid #e4eaf1; border-radius: 12px; background: #fff; }
    h2 { margin: 0 0 16px; font-size: 16px; }
    .form-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 14px; margin-bottom: 16px; }
    label { display: flex; flex-direction: column; gap: 6px; color: #53647b; font-size: 12px; font-weight: 650; }
    label.wide { grid-column: 1 / -1; }
    input, select, textarea { width: 100%; padding: 10px 11px; border: 1px solid #dce4ed; border-radius: 7px; color: #27374e; background: #fff; font: inherit; }
    button { padding: 8px 11px; border: 1px solid #dce4ed; border-radius: 7px; color: #426075; background: #fff; cursor: pointer; font-size: 12px; font-weight: 650; }
    button:disabled { opacity: .6; cursor: wait; }
    button.primary { color: #fff; border-color: #108697; background: #108697; }
    .queue-toolbar { margin-bottom: 14px; }
    .queue-toolbar h2 { margin: 0; }
    .queue-toolbar form, .actions { display: flex; align-items: center; gap: 7px; }
    .queue-toolbar input { width: 210px; }
    .table-wrap { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; font-size: 12px; }
    th, td { padding: 11px; border-bottom: 1px solid #edf0f4; text-align: left; vertical-align: middle; }
    th { color: #6f7f93; background: #f8fafc; font-size: 10px; text-transform: uppercase; }
    .status { padding: 4px 8px; border-radius: 20px; background: #edf2f7; }
    .status[data-status="approved"] { color: #087c56; background: #e6f6ef; }
    .status[data-status="rejected"] { color: #a63f48; background: #fcebed; }
    .status[data-status="completed"] { color: #315b91; background: #eaf1fc; }
    .actions button { padding: 5px 8px; }
    .actions .danger { color: #a63f48; }
    .notice { margin-bottom: 14px; padding: 11px 14px; border-radius: 8px; font-size: 13px; }
    .success { color: #087c56; background: #e6f6ef; }
    .error { color: #a63f48; background: #fcebed; }
    @media (max-width: 650px) {
      .queue-header, .queue-toolbar { align-items: flex-start; flex-direction: column; }
      .form-grid { grid-template-columns: 1fr; }
      label.wide { grid-column: auto; }
      .queue-toolbar form { width: 100%; }
      .queue-toolbar input { flex: 1; width: auto; }
    }
  `]
})
export class WorkQueueComponent implements OnInit {
  queue = 'pharmacy';
  title = 'Pharmacy';
  requestLabel = 'Medication';
  resource = 'pharmacy';
  requests: WorkRequest[] = [];
  patientOptions: WorkRequestOption[] = [];
  providerOptions: WorkRequestOption[] = [];
  searchTerm = '';
  loading = false;
  optionsLoading = false;
  saving = false;
  error = '';
  message = '';
  form = { patientId: null as number | null, providerId: null as number | null, requestName: '', details: '' };
  private readonly apiRoot = `${API_BASE_URL}/work-queues`;

  constructor(
    private readonly http: HttpClient,
    private readonly route: ActivatedRoute,
    private readonly auth: AuthService,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  get canCreate(): boolean {
    return this.auth.hasPermission(this.resource, 'create', this.portalId);
  }

  get canUpdate(): boolean {
    return this.auth.hasPermission(this.resource, 'update', this.portalId);
  }

  ngOnInit(): void {
    this.route.data.subscribe(data => {
      this.queue = String(data['queue'] ?? 'pharmacy');
      this.title = this.queue === 'laboratory' ? 'Lab Technician Queue' : 'Pharmacy Queue';
      this.requestLabel = this.queue === 'laboratory' ? 'Test name' : 'Medication';
      this.resource = this.queue === 'laboratory' ? 'labqueue' : 'pharmacy';
      this.loadOptions();
      this.load();
    });
  }

  private loadOptions(): void {
    if (!this.portalId || !this.facilityId || !this.canCreate) return;
    this.optionsLoading = true;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.http.get<WorkRequestOptions>(`${this.apiRoot}/${this.queue}/options`, { params }).subscribe({
      next: options => {
        this.patientOptions = options.patients ?? [];
        this.providerOptions = options.providers ?? [];
        this.optionsLoading = false;
        this.changeDetector.detectChanges();
      },
      error: error => {
        this.error = this.getErrorMessage(error, 'Could not load patient and provider options.');
        this.optionsLoading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  load(): void {
    if (!this.portalId || !this.facilityId) {
      this.error = 'Select an active portal and facility before opening this queue.';
      return;
    }
    this.loading = true;
    this.error = '';
    let params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    if (this.searchTerm.trim()) params = params.set('searchTerm', this.searchTerm.trim());

    this.http.get<WorkRequest[]>(`${this.apiRoot}/${this.queue}`, { params }).subscribe({
      next: requests => {
        this.requests = requests ?? [];
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: error => {
        this.error = this.getErrorMessage(error, 'Could not load requests.');
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  create(): void {
    if (this.saving || !this.form.patientId || !this.form.requestName.trim()) return;
    this.saving = true;
    this.error = '';
    this.http.post<WorkRequest>(`${this.apiRoot}/${this.queue}`, {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: this.form.patientId,
      providerId: this.form.providerId || null,
      requestName: this.form.requestName.trim(),
      details: this.form.details.trim() || null
    }).subscribe({
      next: () => {
        this.saving = false;
        this.message = 'Request sent successfully.';
        this.form = { patientId: null, providerId: null, requestName: '', details: '' };
        this.load();
      },
      error: error => {
        this.saving = false;
        this.error = this.getErrorMessage(error, 'Could not send this request.');
        this.changeDetector.detectChanges();
      }
    });
  }

  updateStatus(request: WorkRequest, status: 'Approved' | 'Rejected' | 'Completed'): void {
    this.error = '';
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.http.put(
      `${this.apiRoot}/${this.queue}/${request.requestId}/status`,
      { status },
      { params }
    ).subscribe({
      next: () => {
        this.message = `Request ${status.toLowerCase()}.`;
        this.load();
      },
      error: error => {
        this.error = this.getErrorMessage(error, 'Could not update request status.');
        this.changeDetector.detectChanges();
      }
    });
  }

  private get portalId(): number {
    return Number(localStorage.getItem('portalId'));
  }

  private get facilityId(): number {
    return Number(localStorage.getItem('facilityId'));
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'You do not have permission for this queue.';
    const body = error.error as { message?: unknown; detail?: unknown } | null;
    if (typeof body?.message === 'string') return body.message;
    if (typeof body?.detail === 'string') return body.detail;
    return error.status ? `${fallback} (HTTP ${error.status})` : fallback;
  }
}
