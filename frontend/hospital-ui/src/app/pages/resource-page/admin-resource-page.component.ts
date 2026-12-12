import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface ResourceField {
  key: string;
  label: string;
  type: 'text' | 'email' | 'password' | 'number' | 'checkbox' | 'select';
  required?: boolean;
  createOnly?: boolean;
  editOnly?: boolean;
}

interface SelectOption {
  value: number;
  label: string;
  active?: boolean;
  facilityId?: number;
}

interface ResourceDefinition {
  primaryKey: string;
  fields: ResourceField[];
}

interface ApiRecord {
  id?: number;
  fields?: Record<string, unknown>;
  [key: string]: unknown;
}

type ModalMode = 'create' | 'edit' | 'view' | 'delete' | null;

const API_ROOT = API_BASE_URL;

const RESOURCE_DEFINITIONS: Record<string, ResourceDefinition> = {
  users: {
    primaryKey: 'userId',
    fields: [
      { key: 'username', label: 'Username', type: 'text', required: true },
      { key: 'email', label: 'Email', type: 'email', required: true },
      { key: 'firstName', label: 'First name', type: 'text', required: true },
      { key: 'lastName', label: 'Last name', type: 'text', required: true },
      { key: 'phone', label: 'Phone', type: 'text' },
      { key: 'portalId', label: 'Portal', type: 'select', required: true },
      { key: 'isActive', label: 'Active', type: 'checkbox', editOnly: true },
      { key: 'isLocked', label: 'Locked', type: 'checkbox', editOnly: true },
      { key: 'password', label: 'Password', type: 'password', required: true, createOnly: true },
      { key: 'password', label: 'New password (optional)', type: 'password', editOnly: true }
    ]
  },
  facilities: {
    primaryKey: 'facilityId',
    fields: [
      { key: 'portalId', label: 'Portal', type: 'select', required: true },
      { key: 'facilityName', label: 'Facility name', type: 'text', required: true },
      { key: 'facilityCode', label: 'Facility code', type: 'text' },
      { key: 'addressLine1', label: 'Address line 1', type: 'text' },
      { key: 'addressLine2', label: 'Address line 2', type: 'text' },
      { key: 'city', label: 'City', type: 'text' },
      { key: 'state', label: 'State', type: 'text' },
      { key: 'postalCode', label: 'Postal code', type: 'text' },
      { key: 'phone', label: 'Phone', type: 'text' },
      { key: 'isActive', label: 'Active', type: 'checkbox' }
    ]
  },
  portals: {
    primaryKey: 'portalId',
    fields: [
      { key: 'portalName', label: 'Portal name', type: 'text', required: true },
      { key: 'portalAlias', label: 'Portal alias', type: 'text', required: true },
      { key: 'databaseName', label: 'Database name', type: 'text', required: true, createOnly: true },
      { key: 'isActive', label: 'Active', type: 'checkbox' }
    ]
  },
  specialties: {
    primaryKey: 'specialtyId',
    fields: [
      { key: 'specialtyName', label: 'Specialty name', type: 'text', required: true },
      { key: 'isActive', label: 'Active', type: 'checkbox' }
    ]
  },
  userfacilities: {
    primaryKey: 'userFacilityId',
    fields: [
      { key: 'portalId', label: 'Portal', type: 'select', required: true },
      { key: 'userId', label: 'User', type: 'select', required: true },
      { key: 'facilityId', label: 'Facility', type: 'select', required: true },
      { key: 'isDefault', label: 'Default facility', type: 'checkbox' },
      { key: 'isActive', label: 'Active', type: 'checkbox' }
    ]
  },
  userspecialties: {
    primaryKey: 'userSpecialtyId',
    fields: [
      { key: 'userId', label: 'User', type: 'select', required: true },
      { key: 'specialtyId', label: 'Specialty', type: 'select', required: true }
    ]
  },
  roles: {
    primaryKey: 'roleId',
    fields: [
      { key: 'roleName', label: 'Role name', type: 'text', required: true },
      { key: 'roleDescription', label: 'Description', type: 'text' },
      { key: 'isActive', label: 'Active', type: 'checkbox' }
    ]
  },
  userroles: {
    primaryKey: 'userRoleId',
    fields: [
      { key: 'userId', label: 'User', type: 'select', required: true },
      { key: 'roleId', label: 'Role', type: 'select', required: true },
      { key: 'portalId', label: 'Portal', type: 'select', required: true },
      { key: 'facilityId', label: 'Facility', type: 'select' }
    ]
  },
  patientaccounts: {
    primaryKey: 'patientAccountId',
    fields: [
      { key: 'portalId', label: 'Portal', type: 'select', required: true },
      { key: 'userId', label: 'Patient login', type: 'select', required: true },
      { key: 'facilityId', label: 'Facility', type: 'select', required: true },
      { key: 'patientId', label: 'Patient record', type: 'select', required: true }
    ]
  },
  authorization: {
    primaryKey: 'authorizationId',
    fields: [
      { key: 'roleId', label: 'Role', type: 'select', required: true },
      { key: 'tabId', label: 'Tab', type: 'select', required: true },
      { key: 'canView', label: 'View', type: 'checkbox' },
      { key: 'canCreate', label: 'Create', type: 'checkbox' },
      { key: 'canUpdate', label: 'Update', type: 'checkbox' },
      { key: 'canDelete', label: 'Delete', type: 'checkbox' },
      { key: 'canExport', label: 'Export', type: 'checkbox' }
    ]
  }
};

@Component({
  selector: 'app-admin-resource-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './admin-resource-page.component.html',
  styleUrl: './admin-resource-page.component.css'
})
export class AdminResourcePageComponent implements OnInit {
  title = 'Records';
  resource = '';
  rows: Array<Record<string, unknown>> = [];
  columns: string[] = [];
  searchTerm = '';
  loading = false;
  error = '';
  modalMode: ModalMode = null;
  selectedRecord: Record<string, unknown> | null = null;
  form: Record<string, unknown> = {};
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';
  lookups: Record<string, SelectOption[]> = {};
  lookupOptionsLoaded: Record<string, boolean> = {};
  activePortalId: number | null = this.getSelectedPortalId();
  facilityOptionsLoading = false;
  private facilityOptionsRequest = 0;

  constructor(
    private readonly http: HttpClient,
    private readonly route: ActivatedRoute,
    private readonly authService: AuthService,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.route.data.subscribe(data => {
      this.title = String(data['title'] ?? 'Records');
      this.resource = String(data['resource'] ?? '').toLowerCase();
      this.searchTerm = '';
      this.activePortalId = this.getSelectedPortalId();
      this.loadLookups();
      this.load();
    });
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  get definition(): ResourceDefinition {
    return RESOURCE_DEFINITIONS[this.resource];
  }

  get canCreate(): boolean {
    return this.authService.hasPermission(this.resource, 'create', this.activePortalId ?? undefined);
  }

  canUpdate(): boolean {
    return this.authService.hasPermission(this.resource, 'update', this.activePortalId ?? undefined);
  }

  canDelete(): boolean {
    return this.authService.hasPermission(this.resource, 'delete', this.activePortalId ?? undefined);
  }

  get visibleFields(): ResourceField[] {
    return this.definition.fields.filter(field =>
      !(this.modalMode === 'edit' && field.createOnly)
      && !(this.modalMode === 'create' && field.editOnly));
  }

  get modalTitle(): string {
    switch (this.modalMode) {
      case 'create': return `Add ${this.singularTitle}`;
      case 'edit': return `Edit ${this.singularTitle}`;
      case 'view': return `${this.title} details`;
      case 'delete': return `Delete this ${this.singularTitle}?`;
      default: return '';
    }
  }

  get singularTitle(): string {
    const singularTitles: Record<string, string> = {
      users: 'user',
      facilities: 'facility',
      portals: 'portal',
      specialties: 'specialty',
      'user facilities': 'user facility',
      'user specialties': 'user specialty',
      roles: 'role',
      'user roles': 'user role',
      'patient accounts': 'patient account'
    };
    return singularTitles[this.title.toLowerCase()] ?? this.title.toLowerCase();
  }

  onSearchInput(event: Event): void {
    this.searchTerm = (event.target as HTMLInputElement).value;
  }

  load(): void {
    this.loading = true;
    this.error = '';
    let params = new HttpParams();
    if (this.searchTerm.trim()) params = params.set('searchTerm', this.searchTerm.trim());

    if (this.resource === 'users' && this.activePortalId) {
      params = params.set('portalId', this.activePortalId);
    }

    if (!['users', 'facilities', 'portals'].includes(this.resource) && this.activePortalId) {
      params = params.set('portalId', this.activePortalId);
    }

    if (['facilities', 'userfacilities', 'userroles', 'patientaccounts'].includes(this.resource) && this.activePortalId) {
      params = params.set('portalId', this.activePortalId);
    }
    if (this.resource === 'facilities') {
      params = params.set('forAdministration', 'true');
      params = params.set('includeInactive', 'false');
    }

    this.http.get<ApiRecord[]>(this.collectionUrl, { params }).subscribe({
      next: response => {
        this.rows = Array.isArray(response) ? response.map(record => this.normalizeRecord(record)) : [];
        this.columns = this.rows.length
          ? Object.keys(this.rows[0]).filter(key => key !== 'id')
          : [
              this.definition.primaryKey,
              ...this.definition.fields.map(field => field.key),
              ...(this.resource === 'users' ? ['portalName'] : [])
            ];
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, `Could not load ${this.title.toLowerCase()}.`);
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  search(): void {
    this.load();
  }

  openCreate(): void {
    this.modalMode = 'create';
    this.selectedRecord = null;
    this.modalError = '';
    this.form = {};
    for (const field of this.definition.fields) {
      if (field.type === 'checkbox') this.form[field.key] = field.key === 'isActive';
      else if (field.type === 'number') this.form[field.key] = '';
      else this.form[field.key] = '';
    }

    if (['users', 'facilities', 'userfacilities', 'userroles', 'patientaccounts'].includes(this.resource)) {
      this.form['portalId'] = this.activePortalId ?? '';
    }
    this.loadLookups(false);
  }

  onSelectChange(field: ResourceField, value: unknown): void {
    this.form[field.key] = value;
    if (field.key === 'patientId') {
      const patient = this.lookups['patients']?.find(option => option.value === Number(value));
      if (patient?.facilityId) this.form['facilityId'] = patient.facilityId;
      return;
    }
    if (field.key !== 'portalId') return;

    const portalId = Number(value);
    this.activePortalId = Number.isSafeInteger(portalId) && portalId > 0 ? portalId : null;
    this.form['facilityId'] = '';
    this.form['patientId'] = '';
    this.loadFacilitiesForPortal(this.activePortalId);
    this.loadPatientOptions();
  }

  openEdit(record: Record<string, unknown>): void {
    this.openRecord('edit', record);
  }

  openView(record: Record<string, unknown>): void {
    this.openRecord('view', record);
  }

  openDelete(record: Record<string, unknown>): void {
    this.selectedRecord = record;
    this.modalError = '';
    this.modalMode = 'delete';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedRecord = null;
  }

  save(): void {
    if (this.saving || !this.modalMode || (this.modalMode !== 'create' && this.modalMode !== 'edit')) return;

    const request = this.buildRequest();
    if (!request) return;

    const isEditing = this.modalMode === 'edit';
    const id = this.selectedRecord ? this.recordId(this.selectedRecord) : null;
    if (isEditing && id === null) {
      this.modalError = 'The record ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put(`${this.requestCollectionUrl}/${id}`, request)
      : this.http.post(this.requestCollectionUrl, request);

    saveRequest.subscribe({
      next: () => {
        this.saving = false;
        this.closeModal();
        this.message = `${this.singularTitle} ${isEditing ? 'updated' : 'created'} successfully.`;
        this.load();
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, `Could not save this ${this.singularTitle}.`);
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmDelete(): void {
    if (!this.selectedRecord || this.saving) return;
    const id = this.recordId(this.selectedRecord);
    if (id === null) {
      this.modalError = 'The record ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    this.http.delete(this.recordUrl(id)).subscribe({
      next: () => {
        this.saving = false;
        this.closeModal();
        this.message = `${this.singularTitle} deleted successfully.`;
        this.load();
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, `Could not delete this ${this.singularTitle}.`);
        this.changeDetector.detectChanges();
      }
    });
  }

  format(value: unknown): string {
    if (value === null || value === undefined || value === '') return '-';
    if (typeof value === 'boolean') return value ? 'Yes' : 'No';
    return typeof value === 'object' ? JSON.stringify(value) : String(value);
  }

  displayCell(record: Record<string, unknown>, column: string): string {
    const key = this.normalizeKey(column);
    const lookupKey = ({
      userid: 'users',
      roleid: 'roles',
      facilityid: 'facilities',
      portalid: 'portals',
      specialtyid: 'specialties',
      tabid: 'tabs',
      patientid: 'patients'
    } as Record<string, string>)[key];
    const value = this.recordValue(record, column);
    if (lookupKey && value !== null && value !== undefined) {
      const option = this.lookups[lookupKey]?.find(item => item.value === Number(value));
      if (option) return option.label;
    }
    return this.format(value);
  }

  optionsFor(field: ResourceField): SelectOption[] {
    const lookupKeys: Record<string, string> = {
      userId: 'users',
      roleId: 'roles',
      portalId: 'portals',
      facilityId: 'facilities',
      specialtyId: 'specialties',
      tabId: 'tabs',
      patientId: 'patients'
    };
    const lookupKey = lookupKeys[field.key];
    return lookupKey ? this.lookups[lookupKey] ?? [] : [];
  }

  columnLabel(column: string): string {
    return column
      .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
      .replace(/[_-]/g, ' ')
      .replace(/\b\w/g, character => character.toUpperCase());
  }

  recordId(record: Record<string, unknown>): number | null {
    const id = this.findValue(record, 'id') ?? this.findValue(record, this.definition.primaryKey);
    const numberId = Number(id);
    return Number.isSafeInteger(numberId) && numberId > 0 ? numberId : null;
  }

  recordValue(record: Record<string, unknown>, key: string): unknown {
    return this.findValue(record, key);
  }

  isCheckbox(field: ResourceField): boolean {
    return field.type === 'checkbox';
  }

  onCheckboxChange(field: ResourceField, event: Event): void {
    this.form[field.key] = (event.target as HTMLInputElement).checked;
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private get collectionUrl(): string {
    return ['users', 'facilities', 'portals'].includes(this.resource)
      ? `${API_ROOT}/${this.resource}`
      : `${API_ROOT}/admin/resources/${this.resource}`;
  }

  private get requestCollectionUrl(): string {
    if (['users', 'facilities', 'portals'].includes(this.resource) || !this.activePortalId) {
      return this.collectionUrl;
    }
    return `${this.collectionUrl}?portalId=${encodeURIComponent(this.activePortalId)}`;
  }

  private recordUrl(id: number): string {
    const url = `${this.collectionUrl}/${id}`;
    if (['users', 'facilities', 'portals'].includes(this.resource) || !this.activePortalId) return url;
    return `${url}?portalId=${encodeURIComponent(this.activePortalId)}`;
  }

  private loadLookups(reset = true): void {
    if (reset) {
      this.lookups = {};
      this.lookupOptionsLoaded = {};
    }
    const definitions: Array<{ key: string; url: string; id: string; label: string; activeOnly?: boolean }> = [];
    if (this.resource === 'users') {
      definitions.push({
        key: 'portals',
        url: `${API_ROOT}/auth/portals`,
        id: 'portalId',
        label: 'portalName',
        activeOnly: true
      });
    }
    if (['userfacilities', 'userspecialties', 'userroles', 'patientaccounts'].includes(this.resource)) {
      const usersUrl = this.resource === 'patientaccounts' && this.activePortalId
        ? `${API_ROOT}/users?portalId=${this.activePortalId}`
        : `${API_ROOT}/users`;
      definitions.push({ key: 'users', url: usersUrl, id: 'userId', label: 'username' });
    }
    if (['facilities', 'userfacilities', 'userroles', 'patientaccounts'].includes(this.resource)) {
      definitions.push({
        key: 'portals',
        url: this.resource === 'patientaccounts'
          ? `${API_ROOT}/auth/portals`
          : `${API_ROOT}/portals?forAdministration=true`,
        id: 'portalId',
        label: 'portalName',
        activeOnly: true
      });
    }
    if (['userspecialties'].includes(this.resource)) {
      definitions.push({ key: 'specialties', url: `${API_ROOT}/admin/resources/specialties`, id: 'specialtyId', label: 'specialtyName' });
    }
    if (['userroles', 'authorization'].includes(this.resource)) {
      definitions.push({ key: 'roles', url: `${API_ROOT}/admin/resources/roles`, id: 'roleId', label: 'roleName' });
    }
    if (this.resource === 'authorization') {
      definitions.push({ key: 'tabs', url: `${API_ROOT}/admin/resources/options/tabs`, id: 'tabId', label: 'tabName' });
    }

    for (const definition of definitions) {
      this.lookupOptionsLoaded[definition.key] = false;
      this.http.get<ApiRecord[]>(definition.url).subscribe({
        next: records => {
          this.lookups[definition.key] = (records ?? []).map(record => {
            const normalized = this.normalizeRecord(record);
            return {
              value: Number(this.findValue(normalized, definition.id)),
              label: String(this.findValue(normalized, definition.label) ?? `#${this.findValue(normalized, definition.id)}`),
              active: this.toBoolean(this.findValue(normalized, 'isActive'))
            };
          }).filter(option => Number.isSafeInteger(option.value)
            && option.value > 0
            && (!definition.activeOnly || option.active));
          if (definition.key === 'portals'
            && this.resource === 'users'
            && this.authService.hasPermission('users', 'create')) {
            this.lookups['portals'].unshift({
              value: 0,
              label: 'All portals (Super Admin)',
              active: true
            });
          }
          this.lookupOptionsLoaded[definition.key] = true;
          if (definition.key === 'portals') {
            if (!this.lookups['portals'].some(portal => portal.value === this.activePortalId)) {
              this.activePortalId = null;
            }
            if (this.activePortalId) {
              this.loadFacilitiesForPortal(this.activePortalId);
              if (this.resource === 'patientaccounts') this.loadPatientOptions();
            }
          }
          this.changeDetector.detectChanges();
        },
        error: (error: HttpErrorResponse) => {
          const message = this.getErrorMessage(error, `Could not load ${definition.key} options.`);
          if (this.modalMode) this.modalError = message;
          else this.error = message;
          this.lookupOptionsLoaded[definition.key] = true;
          this.changeDetector.detectChanges();
        }
      });
    }
  }

  private loadPatientOptions(): void {
    if (this.resource !== 'patientaccounts' || !this.activePortalId) {
      this.lookups['patients'] = [];
      this.lookupOptionsLoaded['patients'] = true;
      return;
    }

    this.lookupOptionsLoaded['patients'] = false;
    const url = `${API_ROOT}/admin/resources/patientaccounts/options/patients?portalId=${encodeURIComponent(this.activePortalId)}`;
    this.http.get<ApiRecord[]>(url).subscribe({
      next: records => {
        this.lookups['patients'] = (records ?? []).map(record => {
          const normalized = this.normalizeRecord(record);
          return {
            value: Number(this.findValue(normalized, 'patientId')),
            facilityId: Number(this.findValue(normalized, 'facilityId')),
            label: String(this.findValue(normalized, 'label') ?? `Patient #${this.findValue(normalized, 'patientId')}`)
          };
        }).filter(option => Number.isSafeInteger(option.value) && option.value > 0);
        this.lookupOptionsLoaded['patients'] = true;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.lookups['patients'] = [];
        this.lookupOptionsLoaded['patients'] = true;
        const message = this.getErrorMessage(error, 'Could not load patients for this portal.');
        if (this.modalMode) this.modalError = message;
        else this.error = message;
        this.changeDetector.detectChanges();
      }
    });
  }

  private loadFacilitiesForPortal(portalId: number | null, preserveSelection = false): void {
    const requestId = ++this.facilityOptionsRequest;
    if (!portalId) {
      this.lookups['facilities'] = [];
      this.lookupOptionsLoaded['facilities'] = true;
      this.facilityOptionsLoading = false;
      return;
    }

    const selectedFacilityId = preserveSelection ? Number(this.form['facilityId']) : null;
    const params = new HttpParams()
      .set('portalId', portalId)
      .set('forAdministration', 'true')
      .set('includeInactive', 'false');
    this.facilityOptionsLoading = true;
    this.lookupOptionsLoaded['facilities'] = false;
    this.lookups['facilities'] = [];
    this.http.get<ApiRecord[]>(`${API_ROOT}/facilities`, { params }).subscribe({
      next: records => {
        if (requestId !== this.facilityOptionsRequest) return;
        this.lookups['facilities'] = (records ?? []).map(record => {
          const normalized = this.normalizeRecord(record);
          const id = this.findValue(normalized, 'facilityId');
          return {
            value: Number(id),
            label: String(this.findValue(normalized, 'facilityName') ?? `Facility #${id}`)
          };
        }).filter(option => Number.isSafeInteger(option.value) && option.value > 0);
        this.lookupOptionsLoaded['facilities'] = true;
        if (preserveSelection && selectedFacilityId) {
          const stillAvailable = this.lookups['facilities'].some(option => option.value === selectedFacilityId);
          if (stillAvailable) this.form['facilityId'] = selectedFacilityId;
        }
        this.facilityOptionsLoading = false;
        this.lookupOptionsLoaded['facilities'] = true;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        if (requestId !== this.facilityOptionsRequest) return;
        this.facilityOptionsLoading = false;
        const message = this.getErrorMessage(error, 'Could not load facilities for this portal.');
        if (this.modalMode) this.modalError = message;
        else this.error = message;
        this.changeDetector.detectChanges();
      }
    });
  }

  private getSelectedPortalId(): number | null {
    const portalId = Number(localStorage.getItem('portalId'));
    return Number.isSafeInteger(portalId) && portalId > 0 ? portalId : null;
  }

  private openRecord(mode: 'edit' | 'view', record: Record<string, unknown>): void {
    const id = this.recordId(record);
    if (id === null) {
      this.modalMode = mode;
      this.modalError = 'The record ID is missing. Refresh the list and try again.';
      return;
    }

    this.modalMode = mode;
    this.selectedRecord = record;
    this.modalLoading = true;
    this.modalError = '';
    if (mode === 'edit') this.loadLookups(false);
    this.http.get<ApiRecord>(this.recordUrl(id)).subscribe({
      next: response => {
        const details = this.normalizeRecord(response);
        this.selectedRecord = details;
        if (mode === 'edit') {
          this.form = {};
          for (const field of this.visibleFields) {
            const value = this.findValue(details, field.key);
            this.form[field.key] = field.type === 'checkbox'
              ? this.toBoolean(value)
              : value ?? '';
          }
          if (['facilities', 'userfacilities', 'userroles', 'patientaccounts'].includes(this.resource)) {
            const portalId = Number(this.findValue(details, 'portalId'));
            this.activePortalId = Number.isSafeInteger(portalId) && portalId > 0
              ? portalId
              : this.getSelectedPortalId();
            this.form['portalId'] = this.activePortalId ?? '';
            this.loadFacilitiesForPortal(this.activePortalId, true);
          }
        }
        this.modalLoading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, `Could not load ${this.singularTitle} details.`);
        this.changeDetector.detectChanges();
      }
    });
  }

  private buildRequest(): Record<string, unknown> | null {
    const fields = this.visibleFields;
    const body: Record<string, unknown> = {};
    for (const field of fields) {
      const value = this.form[field.key];
      if (field.required && (value === null || value === undefined || String(value).trim() === '')) {
        this.modalError = `${field.label} is required.`;
        return null;
      }
      if (field.type === 'number') {
        body[field.key] = value === '' || value === null ? null : Number(value);
      } else if (field.type === 'checkbox') {
        body[field.key] = this.toBoolean(value);
      } else if (field.type === 'select') {
        body[field.key] = value === '' || value === null ? null : Number(value);
      } else {
        body[field.key] = typeof value === 'string' && value.trim() === '' ? null : value;
      }
    }

    if (this.resource === 'portals') return body;
    if (this.resource === 'users' || this.resource === 'facilities') return body;
    if (this.resource === 'authorization') return { fields: body };
    return { fields: body };
  }

  private toBoolean(value: unknown): boolean {
    if (typeof value === 'boolean') return value;
    if (typeof value === 'number') return value === 1;
    if (typeof value === 'string') return value === '1' || value.toLowerCase() === 'true';
    return false;
  }
  private normalizeRecord(record: ApiRecord): Record<string, unknown> {
    return record.fields
      ? { id: record.id, ...record.fields }
      : { ...record };
  }

  private findValue(record: Record<string, unknown>, key: string): unknown {
    const normalizedKey = this.normalizeKey(key);
    const matchingKey = Object.keys(record).find(candidate => this.normalizeKey(candidate) === normalizedKey);
    return matchingKey ? record[matchingKey] : undefined;
  }

  private normalizeKey(key: string): string {
    return key.replace(/[^a-z0-9]/gi, '').toLowerCase();
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return `You do not have permission to manage ${this.title.toLowerCase()}.`;
    if (error.status === 404) return 'This record no longer exists. Refresh the list and try again.';

    const response = error.error as { message?: unknown; detail?: unknown; title?: unknown; errors?: unknown } | null;
    if (typeof response?.message === 'string') return response.message;
    if (typeof response?.detail === 'string') return response.detail;
    if (response?.errors && typeof response.errors === 'object') {
      const messages = Object.values(response.errors).flatMap(value =>
        Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : []);
      if (messages.length) return messages.join(' ');
    }
    if (typeof response?.title === 'string') return response.title;
    return error.status ? `${fallback} (HTTP ${error.status})` : fallback;
  }
}
