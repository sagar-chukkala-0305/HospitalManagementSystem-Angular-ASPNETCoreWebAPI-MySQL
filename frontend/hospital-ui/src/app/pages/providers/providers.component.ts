import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface ProviderRecord {
  providerId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  firstName: string;
  lastName: string;
  specialty: string;
  npi: string;
  phone: string;
  email: string;
  isActive: boolean;
  createdOn: string;
  updatedOn?: string | null;
}

interface ApiResponse<T> {
  success: boolean;
  message?: string;
  errors?: string[];
  data?: T;
}

interface ProviderList {
  items: ProviderRecord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

type ProviderModalMode = 'create' | 'edit' | 'view' | 'delete' | null;

const PROVIDERS_API = `${API_BASE_URL}/providers`;

@Component({
  selector: 'app-providers',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './providers.component.html',
  styleUrl: '../appointments/appointments.component.css'
})
export class ProvidersComponent implements OnInit {
  providers: ProviderRecord[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: ProviderModalMode = null;
  selectedProvider: ProviderRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly providerForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('providers', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('providers', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('providers', 'delete', this.portalId); }

  private get portalId(): number {
    return Number(localStorage.getItem('portalId'));
  }

  private get facilityId(): number {
    return Number(localStorage.getItem('facilityId'));
  }

  constructor(
    private readonly http: HttpClient,
    private readonly changeDetector: ChangeDetectorRef,
    private readonly formBuilder: FormBuilder,
    private readonly authService: AuthService
  ) {
    this.providerForm = this.formBuilder.group({
      firstName: ['', [Validators.required, Validators.maxLength(100)]],
      lastName: ['', [Validators.required, Validators.maxLength(100)]],
      specialty: ['', Validators.maxLength(120)],
      npi: ['', Validators.maxLength(20)],
      phone: ['', Validators.maxLength(30)],
      email: ['', [Validators.email, Validators.maxLength(254)]],
      isActive: [true]
    });
  }

  ngOnInit(): void {
    this.loadProviders();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadProviders(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading providers.';
      this.loading = false;
      this.changeDetector.detectChanges();
      return;
    }

    this.http.post<ApiResponse<ProviderList>>(`${PROVIDERS_API}/list`, {
      portalId,
      facilityId,
      pageNumber: this.pageNumber,
      pageSize: this.pageSize,
      searchTerm: this.searchTerm.trim()
    }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The provider list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.providers = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.providers.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load providers. Please try again.');
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  onSearchInput(event: Event): void {
    this.searchTerm = (event.target as HTMLInputElement).value;
    this.pageNumber = 1;
  }

  changePage(pageNumber: number): void {
    if (pageNumber < 1 || pageNumber > this.totalPages || pageNumber === this.pageNumber) return;
    this.pageNumber = pageNumber;
    this.loadProviders();
  }

  openCreate(): void {
    this.selectedProvider = null;
    this.modalLoading = false;
    this.modalError = '';
    this.providerForm.reset({
      firstName: '',
      lastName: '',
      specialty: '',
      npi: '',
      phone: '',
      email: '',
      isActive: true
    });
    this.modalMode = 'create';
  }

  openEdit(provider: ProviderRecord): void {
    this.openProviderModal('edit', provider);
  }

  openView(provider: ProviderRecord): void {
    this.openProviderModal('view', provider);
  }

  openDelete(provider: ProviderRecord): void {
    this.selectedProvider = provider;
    this.modalError = '';
    this.modalMode = 'delete';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedProvider = null;
  }

  saveProvider(): void {
    if (this.providerForm.invalid || this.saving) {
      this.providerForm.markAllAsTouched();
      return;
    }

    const values = this.providerForm.getRawValue();
    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      firstName: String(values.firstName).trim(),
      lastName: String(values.lastName).trim(),
      specialty: String(values.specialty ?? '').trim(),
      npi: String(values.npi ?? '').trim(),
      phone: String(values.phone ?? '').trim(),
      email: String(values.email ?? '').trim(),
      isActive: Boolean(values.isActive)
    };
    const isEditing = this.modalMode === 'edit';
    const providerId = this.selectedProvider?.providerId;
    if (isEditing && !providerId) {
      this.modalError = 'The provider ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<ProviderRecord>>(`${PROVIDERS_API}/${providerId}`, request)
      : this.http.post<ApiResponse<ProviderRecord>>(PROVIDERS_API, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The provider could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (
          isEditing ? 'Provider updated successfully.' : 'Provider created successfully.'
        ));
        this.loadProviders();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The provider could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmDelete(): void {
    if (!this.selectedProvider || this.saving) return;

    const provider = this.selectedProvider;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<ProviderRecord>>(
      `${PROVIDERS_API}/${provider.providerId}`,
      { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The provider could not be deactivated.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Provider deactivated successfully.');
        this.loadProviders();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The provider could not be deactivated.');
        this.changeDetector.detectChanges();
      }
    });
  }

  displayDate(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private openProviderModal(
    mode: 'edit' | 'view',
    provider: ProviderRecord
  ): void {
    this.modalMode = mode;
    this.selectedProvider = provider;
    this.modalLoading = true;
    this.modalError = '';
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);

    this.http.get<ApiResponse<ProviderRecord>>(
      `${PROVIDERS_API}/${provider.providerId}`,
      { params }
    ).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Provider details could not be loaded.';
        } else {
          this.selectedProvider = response.data;
          if (mode === 'edit') this.populateForm(response.data);
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Provider details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  private populateForm(provider: ProviderRecord): void {
    this.providerForm.reset({
      firstName: provider.firstName,
      lastName: provider.lastName,
      specialty: provider.specialty ?? '',
      npi: provider.npi ?? '',
      phone: provider.phone ?? '',
      email: provider.email ?? '',
      isActive: provider.isActive
    });
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'Your account does not have permission to manage providers in this facility.';
    return error.error?.message || error.error?.title || fallback;
  }

  private showMessage(message: string): void {
    this.message = message;
    this.changeDetector.detectChanges();
    window.setTimeout(() => {
      this.message = '';
      this.changeDetector.detectChanges();
    }, 5000);
  }
}
