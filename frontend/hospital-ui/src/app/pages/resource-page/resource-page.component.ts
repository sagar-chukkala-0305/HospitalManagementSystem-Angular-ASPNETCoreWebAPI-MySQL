import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

interface ApiRow {
  id?: number;
  fields?: Record<string, unknown>;
  [key: string]: unknown;
}

@Component({
  selector: 'app-resource-page',
  standalone: true,
  imports: [CommonModule],
  template: `
    <section class="resource-page">
      <div class="resource-heading">
        <div>
          <p class="resource-eyebrow">DATA DIRECTORY</p>
          <h1>{{ title }}</h1>
          <p class="resource-description">Browse and search records available to your account.</p>
        </div>
        <div class="resource-actions">
          <label class="search-box">
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <circle cx="10.8" cy="10.8" r="6.8"></circle>
              <path d="m16 16 4.5 4.5"></path>
            </svg>
            <input
              type="search"
              [attr.aria-label]="'Search ' + title"
              [placeholder]="'Search ' + title.toLowerCase()"
              [value]="searchTerm"
              (input)="onSearchInput($event)">
          </label>
          <button class="refresh-button" type="button" [disabled]="loading" (click)="load()">
            <span aria-hidden="true">↻</span>
            Refresh
          </button>
        </div>
      </div>

      <div class="loading-panel" *ngIf="loading" role="status" aria-live="polite">
        <span class="loading-indicator"></span>
        <span>Loading {{ title.toLowerCase() }}...</span>
      </div>

      <div class="error-panel" *ngIf="error" role="alert">
        <div>
          <strong>Could not load {{ title.toLowerCase() }}</strong>
          <p>{{ error }}</p>
        </div>
        <button type="button" (click)="load()">Try again</button>
      </div>

      <div class="records-panel" *ngIf="!loading && !error">
        <div class="records-toolbar">
          <div>
            <strong>{{ title }}</strong>
            <span class="record-count">{{ rows.length }} {{ rows.length === 1 ? 'record' : 'records' }}</span>
          </div>
          <span class="facility-scope" *ngIf="endpoint.startsWith('portal/')">
            <span></span> Portal dataset
          </span>
        </div>

        <div class="table-scroll" *ngIf="columns.length > 0; else noColumns">
          <table>
            <thead>
              <tr><th *ngFor="let column of columns">{{ columnLabel(column) }}</th></tr>
            </thead>
            <tbody>
              <tr *ngFor="let row of rows">
                <td *ngFor="let column of columns" [title]="format(row[column])">{{ format(row[column]) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <ng-template #noColumns>
          <div class="empty-state">
            <span class="empty-icon" aria-hidden="true">—</span>
            <strong>No records to display</strong>
            <p>{{ searchTerm ? 'Try another search term.' : 'There are no records available in this table yet.' }}</p>
          </div>
        </ng-template>
      </div>
    </section>
  `,
  styles: [`
    :host { display: block; }
    .resource-page { max-width: 1280px; margin: 0 auto; }
    .resource-heading {
      display: flex;
      align-items: flex-end;
      justify-content: space-between;
      gap: 20px;
      margin-bottom: 25px;
    }
    .resource-eyebrow {
      margin: 0 0 8px;
      color: #138690;
      font-size: 9px;
      font-weight: 800;
      letter-spacing: 1.65px;
    }
    .resource-heading h1 {
      margin: 0;
      color: #1d2b41;
      font-size: clamp(25px, 3vw, 32px);
      font-weight: 750;
      letter-spacing: -0.8px;
    }
    .resource-description { margin: 8px 0 0; color: #7d899a; font-size: 12px; }
    .resource-actions { display: flex; align-items: center; gap: 9px; }
    .search-box {
      display: flex;
      width: min(300px, 34vw);
      min-height: 38px;
      align-items: center;
      gap: 9px;
      padding: 0 11px;
      border: 1px solid #e1e8ef;
      border-radius: 8px;
      background: #fff;
    }
    .search-box:focus-within { border-color: #9dcfd2; box-shadow: 0 0 0 3px rgba(21, 148, 163, 0.08); }
    .search-box svg { width: 15px; height: 15px; flex: 0 0 auto; stroke: #8b98a9; stroke-width: 1.8; }
    .search-box input { width: 100%; min-width: 0; border: 0; outline: 0; color: #2a3a50; background: transparent; font-size: 11px; }
    .search-box input::placeholder { color: #a0aab6; }
    .refresh-button, .error-panel button {
      display: inline-flex;
      min-height: 38px;
      align-items: center;
      justify-content: center;
      gap: 8px;
      padding: 0 12px;
      border: 1px solid #dfe7ed;
      border-radius: 8px;
      color: #4a5b70;
      background: #fff;
      font-size: 10px;
      font-weight: 650;
    }
    .refresh-button:hover:not(:disabled), .error-panel button:hover { border-color: #b7dadd; color: #0e7f89; background: #f7fcfc; }
    .refresh-button:disabled { cursor: wait; opacity: 0.6; }
    .refresh-button span { font-size: 17px; line-height: 1; }
    .records-panel { overflow: hidden; border: 1px solid #e5ebf1; border-radius: 12px; background: #fff; box-shadow: 0 3px 12px rgba(34, 55, 81, 0.025); }
    .records-toolbar { display: flex; min-height: 57px; align-items: center; justify-content: space-between; gap: 15px; padding: 0 18px; border-bottom: 1px solid #edf1f5; }
    .records-toolbar > div { display: flex; align-items: center; gap: 10px; }
    .records-toolbar strong { color: #2b3a4e; font-size: 11px; }
    .record-count { color: #8c98a7; font-size: 9px; }
    .facility-scope { display: inline-flex; align-items: center; gap: 7px; color: #7d8998; font-size: 9px; }
    .facility-scope span { width: 6px; height: 6px; border-radius: 50%; background: #47b79b; }
    .table-scroll { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; text-align: left; }
    thead { background: #f8fafc; }
    th { padding: 12px 15px; border-bottom: 1px solid #edf1f5; color: #7e8a9b; font-size: 9px; font-weight: 750; letter-spacing: 0.45px; white-space: nowrap; }
    td { max-width: 320px; overflow: hidden; padding: 12px 15px; border-bottom: 1px solid #f0f3f6; color: #4b5a6e; font-size: 10px; text-overflow: ellipsis; white-space: nowrap; }
    tbody tr:last-child td { border-bottom: 0; }
    tbody tr:hover { background: #fbfdfd; }
    .empty-state { display: flex; min-height: 220px; align-items: center; justify-content: center; flex-direction: column; padding: 25px; text-align: center; }
    .empty-icon { display: grid; width: 38px; height: 38px; place-items: center; margin-bottom: 11px; border-radius: 11px; color: #168a93; background: #e7f5f4; font-size: 17px; font-weight: 700; }
    .empty-state strong { color: #425269; font-size: 12px; }
    .empty-state p { margin: 5px 0 0; color: #8d99a8; font-size: 10px; }
    .loading-panel { display: flex; min-height: 190px; align-items: center; justify-content: center; gap: 11px; border: 1px solid #e8edf2; border-radius: 12px; color: #748297; background: #fff; font-size: 12px; }
    .loading-indicator { width: 18px; height: 18px; border: 2px solid #d5e8e9; border-top-color: #168a93; border-radius: 50%; animation: spin 750ms linear infinite; }
    .error-panel { display: flex; align-items: center; justify-content: space-between; gap: 20px; padding: 20px; border: 1px solid #f0d7d8; border-radius: 12px; background: #fffafa; }
    .error-panel strong { color: #8d4248; font-size: 13px; }
    .error-panel p { margin: 5px 0 0; color: #9b7377; font-size: 11px; }
    @keyframes spin { to { transform: rotate(360deg); } }
    @media (max-width: 760px) {
      .resource-heading { align-items: flex-start; flex-direction: column; }
      .resource-actions { width: 100%; }
      .search-box { width: auto; flex: 1; }
      td { max-width: 220px; }
    }
    @media (max-width: 480px) {
      .resource-actions { align-items: stretch; }
      .refresh-button { padding: 0 9px; }
      .records-toolbar { padding: 0 12px; }
      .facility-scope { display: none; }
      th, td { padding-right: 11px; padding-left: 11px; }
      .error-panel { align-items: flex-start; flex-direction: column; }
    }
    @media (prefers-reduced-motion: reduce) { .loading-indicator { animation-duration: 1.5s; } }
  `]
})
export class ResourcePageComponent implements OnInit {
  title = 'Records';
  endpoint = '';
  resource = '';
  rows: Array<Record<string, unknown>> = [];
  columns: string[] = [];
  searchTerm = '';
  loading = false;
  error = '';

  constructor(
    private readonly http: HttpClient,
    private readonly route: ActivatedRoute,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.route.data.subscribe(data => {
      this.title = String(data['title'] ?? 'Records');
      this.endpoint = String(data['endpoint'] ?? '');
      this.resource = String(data['resource'] ?? '');
      this.load();
    });
  }

  onSearchInput(event: Event): void {
    this.searchTerm = (event.target as HTMLInputElement).value;
    this.load();
  }

  format(value: unknown): string {
    if (value === null || value === undefined || value === '') return '-';
    return typeof value === 'object' ? JSON.stringify(value) : String(value);
  }

  columnLabel(column: string): string {
    return column
      .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
      .replace(/[_-]/g, ' ')
      .replace(/\b\w/g, character => character.toUpperCase());
  }

  load(): void {
    const portalId = localStorage.getItem('portalId');
    let url = `http://localhost:5080/api/${this.endpoint.replace(/^\/+/, '')}`;
    if (this.endpoint.startsWith('portal/')) {
      url = `http://localhost:5080/api/portal-data/${this.resource}`;
    } else if (this.endpoint === 'central/users') {
      url = 'http://localhost:5080/api/users';
    } else if (this.endpoint === 'central/facilities') {
      url = 'http://localhost:5080/api/facilities';
    } else if (this.endpoint === 'central/portals') {
      url = 'http://localhost:5080/api/portals';
    } else if (this.endpoint.startsWith('central/')) {
      url = `http://localhost:5080/api/admin/resources/${this.resource}`;
    }

    let params = new HttpParams();
    if (this.endpoint.startsWith('portal/')) {
      params = params.set('portalId', portalId ?? '');
    } else if (this.endpoint === 'central/facilities' && portalId) {
      params = params.set('portalId', portalId);
    }
    if (this.searchTerm.trim()) {
      params = params.set('searchTerm', this.searchTerm.trim());
    }

    this.loading = true;
    this.error = '';
    this.http.get<ApiRow[]>(url, { params }).subscribe({
      next: response => {
        this.rows = Array.isArray(response)
          ? response.map(row => row.fields ? { id: row.id, ...row.fields } : row)
          : [];
        this.columns = this.rows.length ? Object.keys(this.rows[0]) : [];
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: error => {
        this.error = error.status === 403
          ? `Your account does not have permission to view ${this.title.toLowerCase()}.`
          : error.status === 401
            ? 'Your session has expired. Please sign in again.'
            : `Could not load ${this.title.toLowerCase()}.`;
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }
}
