import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface LaboratoryRecord {
  labId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  patientId: number;
  patientName: string;
  providerId: number | null;
  providerName: string | null;
  appointmentId: number | null;
  appointmentDate: string | null;
  labName: string;
  orderDate: string;
  resultDate: string | null;
  resultValue: string | null;
  units: string | null;
  referenceRange: string | null;
  status: string;
  notes: string | null;
  createdOn: string;
  updatedOn: string | null;
}

interface LaboratoryOption {
  id: number;
  label: string;
  patientId?: number | null;
  providerId?: number | null;
  appointmentDate?: string | null;
}

interface LaboratoryOptions {
  patients: LaboratoryOption[];
  providers: LaboratoryOption[];
  appointments: LaboratoryOption[];
}

interface LaboratoryList {
  items: LaboratoryRecord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

interface ApiResponse<T> {
  success: boolean;
  message?: string;
  errors?: string[];
  data?: T;
}

type LaboratoryModalMode = 'create' | 'edit' | 'view' | 'cancel' | null;

const API_ROOT = API_BASE_URL;

@Component({
  selector: 'app-laboratory',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './laboratory.component.html',
  styleUrl: '../appointments/appointments.component.css'
})
export class LaboratoryComponent implements OnInit {
  laboratories: LaboratoryRecord[] = [];
  patients: LaboratoryOption[] = [];
  providers: LaboratoryOption[] = [];
  appointments: LaboratoryOption[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: LaboratoryModalMode = null;
  selectedLaboratory: LaboratoryRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly laboratoryForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('labs', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('labs', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('labs', 'delete', this.portalId); }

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
    this.laboratoryForm = this.formBuilder.group({
      patientId: [null, Validators.required],
      providerId: [null, Validators.required],
      appointmentId: [null],
      labName: ['', [Validators.required, Validators.maxLength(200)]],
      orderDate: ['', Validators.required],
      resultDate: [''],
      resultValue: ['', Validators.maxLength(200)],
      units: ['', Validators.maxLength(50)],
      referenceRange: ['', Validators.maxLength(100)],
      status: ['Ordered', Validators.required],
      notes: ['', Validators.maxLength(2000)]
    });
  }

  ngOnInit(): void {
    this.loadLaboratories();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadLaboratories(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading laboratory records.';
      this.loading = false;
      this.changeDetector.detectChanges();
      return;
    }

    let params = new HttpParams()
      .set('portalId', portalId)
      .set('facilityId', facilityId)
      .set('pageNumber', this.pageNumber)
      .set('pageSize', this.pageSize);
    if (this.searchTerm.trim()) {
      params = params.set('searchTerm', this.searchTerm.trim());
    }

    this.http.get<ApiResponse<LaboratoryList>>(`${API_ROOT}/laboratory`, { params }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The laboratory list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.laboratories = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.laboratories.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load laboratory records. Please try again.');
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
    this.loadLaboratories();
  }

  canModify(laboratory: LaboratoryRecord): boolean {
    return laboratory.status.toLowerCase() !== 'cancelled';
  }

  openCreate(): void {
    this.selectedLaboratory = null;
    this.resetForm();
    this.modalMode = 'create';
    this.modalLoading = true;
    this.modalError = '';
    this.loadOptions().subscribe({
      next: response => {
        this.modalLoading = false;
        this.setOptions(response);
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error,
          'Patients, providers, and appointments for this facility could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openEdit(laboratory: LaboratoryRecord): void {
    this.modalMode = 'edit';
    this.selectedLaboratory = laboratory;
    this.modalLoading = true;
    this.modalError = '';
    forkJoin({
      options: this.loadOptions(),
      laboratory: this.getLaboratory(laboratory.labId)
    }).subscribe({
      next: result => {
        this.modalLoading = false;
        this.setOptions(result.options);
        if (!result.laboratory.success || !result.laboratory.data) {
          this.modalError = result.laboratory.message || 'Laboratory details could not be loaded.';
        } else {
          this.selectedLaboratory = result.laboratory.data;
          this.preserveExistingSelections(result.laboratory.data);
          this.populateForm(result.laboratory.data);
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error,
          'Laboratory details and facility options could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openView(laboratory: LaboratoryRecord): void {
    this.modalMode = 'view';
    this.selectedLaboratory = laboratory;
    this.modalLoading = true;
    this.modalError = '';
    this.getLaboratory(laboratory.labId).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Laboratory details could not be loaded.';
        } else {
          this.selectedLaboratory = response.data;
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Laboratory details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  openCancel(laboratory: LaboratoryRecord): void {
    this.selectedLaboratory = laboratory;
    this.modalError = '';
    this.modalMode = 'cancel';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedLaboratory = null;
  }

  saveLaboratory(): void {
    if (this.laboratoryForm.invalid || this.saving) {
      this.laboratoryForm.markAllAsTouched();
      return;
    }

    const values = this.laboratoryForm.getRawValue();
    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: Number(values.patientId),
      providerId: Number(values.providerId),
      appointmentId: values.appointmentId ? Number(values.appointmentId) : null,
      labName: String(values.labName).trim(),
      orderDate: values.orderDate,
      resultDate: values.resultDate || null,
      resultValue: String(values.resultValue ?? '').trim() || null,
      units: String(values.units ?? '').trim() || null,
      referenceRange: String(values.referenceRange ?? '').trim() || null,
      status: String(values.status),
      notes: String(values.notes ?? '').trim() || null
    };

    const isEditing = this.modalMode === 'edit';
    const labId = this.selectedLaboratory?.labId;
    if (isEditing && !labId) {
      this.modalError = 'The laboratory record ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<LaboratoryRecord>>(
        `${API_ROOT}/laboratory/${labId}`, request)
      : this.http.post<ApiResponse<LaboratoryRecord>>(`${API_ROOT}/laboratory`, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The laboratory order could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (isEditing
          ? 'Laboratory order updated successfully.'
          : 'Laboratory order created successfully.'));
        this.loadLaboratories();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The laboratory order could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmCancel(): void {
    if (!this.selectedLaboratory || this.saving) return;

    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<LaboratoryRecord>>(
      `${API_ROOT}/laboratory/${this.selectedLaboratory.labId}`, { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The laboratory order could not be cancelled.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Laboratory order cancelled successfully.');
        this.loadLaboratories();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The laboratory order could not be cancelled.');
        this.changeDetector.detectChanges();
      }
    });
  }

  onPatientChanged(): void {
    const appointmentId = Number(this.laboratoryForm.get('appointmentId')?.value);
    const patientId = Number(this.laboratoryForm.get('patientId')?.value);
    const appointment = this.appointments.find(item => item.id === appointmentId);
    if (appointment && appointment.patientId !== patientId) {
      this.laboratoryForm.patchValue({ appointmentId: null });
    }
  }

  onProviderChanged(): void {
    const appointmentId = Number(this.laboratoryForm.get('appointmentId')?.value);
    const providerId = Number(this.laboratoryForm.get('providerId')?.value);
    const appointment = this.appointments.find(item => item.id === appointmentId);
    if (appointment && appointment.providerId !== providerId) {
      this.laboratoryForm.patchValue({ appointmentId: null });
    }
  }

  onAppointmentChanged(): void {
    const appointmentId = Number(this.laboratoryForm.get('appointmentId')?.value);
    const appointment = this.appointments.find(item => item.id === appointmentId);
    if (appointment?.patientId && appointment.providerId) {
      this.laboratoryForm.patchValue({
        patientId: appointment.patientId,
        providerId: appointment.providerId
      });
    }
  }

  displayDate(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
  }

  dateTimeInputValue(value?: string | null): string {
    return value ? value.slice(0, 16) : '';
  }

  statusClass(status: string): string {
    return status.toLowerCase().replace(/\s+/g, '-');
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private loadOptions(): Observable<ApiResponse<LaboratoryOptions>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<LaboratoryOptions>>(
      `${API_ROOT}/laboratory/options`, { params });
  }

  private setOptions(response: ApiResponse<LaboratoryOptions>): void {
    if (!response.success || !response.data) {
      this.modalError = response.message || 'Laboratory options could not be loaded.';
      return;
    }

    this.patients = response.data.patients ?? [];
    this.providers = response.data.providers ?? [];
    this.appointments = response.data.appointments ?? [];
  }

  private getLaboratory(labId: number): Observable<ApiResponse<LaboratoryRecord>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<LaboratoryRecord>>(
      `${API_ROOT}/laboratory/${labId}`, { params });
  }

  private resetForm(): void {
    const now = new Date();
    const localNow = new Date(now.getTime() - now.getTimezoneOffset() * 60000);
    this.laboratoryForm.reset({
      patientId: null,
      providerId: null,
      appointmentId: null,
      labName: '',
      orderDate: localNow.toISOString().slice(0, 16),
      resultDate: '',
      resultValue: '',
      units: '',
      referenceRange: '',
      status: 'Ordered',
      notes: ''
    });
  }

  private populateForm(laboratory: LaboratoryRecord): void {
    this.laboratoryForm.reset({
      patientId: laboratory.patientId,
      providerId: laboratory.providerId,
      appointmentId: laboratory.appointmentId,
      labName: laboratory.labName,
      orderDate: this.dateTimeInputValue(laboratory.orderDate),
      resultDate: this.dateTimeInputValue(laboratory.resultDate),
      resultValue: laboratory.resultValue ?? '',
      units: laboratory.units ?? '',
      referenceRange: laboratory.referenceRange ?? '',
      status: laboratory.status,
      notes: laboratory.notes ?? ''
    });
  }

  private preserveExistingSelections(laboratory: LaboratoryRecord): void {
    if (!this.patients.some(option => option.id === laboratory.patientId)) {
      this.patients = [
        ...this.patients,
        { id: laboratory.patientId, label: laboratory.patientName }
      ];
    }
    if (laboratory.providerId
      && !this.providers.some(option => option.id === laboratory.providerId)) {
      this.providers = [
        ...this.providers,
        { id: laboratory.providerId, label: laboratory.providerName || 'Previously assigned provider' }
      ];
    }
    if (laboratory.appointmentId
      && !this.appointments.some(option => option.id === laboratory.appointmentId)) {
      this.appointments = [
        ...this.appointments,
        {
          id: laboratory.appointmentId,
          label: `APT-${laboratory.appointmentId} — previously linked appointment`,
          patientId: laboratory.patientId,
          providerId: laboratory.providerId,
          appointmentDate: laboratory.appointmentDate
        }
      ];
    }
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) {
      return 'Your account does not have permission to manage laboratory records in this facility.';
    }
    return error.error?.message || error.error?.title || fallback;
  }

  private showMessage(message: string): void {
    this.message = message;
    this.changeDetector.detectChanges();
  }
}
