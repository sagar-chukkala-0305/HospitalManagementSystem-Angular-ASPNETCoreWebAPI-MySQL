import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface AppointmentRecord {
  appointmentId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  patientId: number;
  patientName: string;
  providerId: number;
  providerName: string;
  appointmentDate: string;
  appointmentType: string;
  reason: string;
  status: string;
  notes?: string;
  createdOn?: string;
  updatedOn?: string | null;
}

interface PatientOption {
  patientId: number;
  portalId: number;
  facilityId: number;
  medicalRecordNumber: string;
  firstName: string;
  lastName: string;
  isActive: boolean;
}

interface ProviderOption {
  providerId: number;
  portalId: number;
  facilityId: number;
  firstName: string;
  lastName: string;
  specialty?: string;
  isActive: boolean;
}

interface ApiResponse<T> {
  success: boolean;
  message?: string;
  errors?: string[];
  data?: T;
}

interface PatientList {
  items?: PatientOption[];
  patients?: PatientOption[];
}

interface AppointmentList {
  items: AppointmentRecord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

interface AppointmentOptions {
  patients: ApiResponse<PatientList>;
  providers: ProviderOption[];
}

type AppointmentModalMode = 'create' | 'edit' | 'view' | 'delete' | null;

const API_ROOT = API_BASE_URL;

@Component({
  selector: 'app-appointments',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './appointments.component.html',
  styleUrl: './appointments.component.css'
})
export class AppointmentsComponent implements OnInit {
  appointments: AppointmentRecord[] = [];
  availablePatients: PatientOption[] = [];
  availableProviders: ProviderOption[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: AppointmentModalMode = null;
  selectedAppointment: AppointmentRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly appointmentForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('appointments', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('appointments', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('appointments', 'delete', this.portalId); }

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
    this.appointmentForm = this.formBuilder.group({
      patientId: [null, Validators.required],
      providerId: [null, Validators.required],
      appointmentDate: ['', Validators.required],
      appointmentType: ['Follow-up', [Validators.required, Validators.maxLength(100)]],
      reason: ['', [Validators.required, Validators.maxLength(500)]],
      status: ['Scheduled', Validators.required],
      notes: ['', Validators.maxLength(2000)]
    });
  }

  ngOnInit(): void {
    this.loadAppointments();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadAppointments(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading appointments.';
      this.loading = false;
      this.changeDetector.detectChanges();
      return;
    }

    const params = new HttpParams()
      .set('portalId', portalId)
      .set('facilityId', facilityId)
      .set('pageNumber', this.pageNumber)
      .set('pageSize', this.pageSize)
      .set('searchTerm', this.searchTerm.trim());

    this.http.get<ApiResponse<AppointmentList>>(`${API_ROOT}/appointments`, { params }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The appointment list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.appointments = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.appointments.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.changeDetector.detectChanges();
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load appointments. Please try again.');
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
    this.loadAppointments();
  }

  canModify(appointment: AppointmentRecord): boolean {
    const status = appointment.status.toLowerCase();
    return status !== 'cancelled' && status !== 'completed';
  }

  openCreate(): void {
    this.selectedAppointment = null;
    this.availablePatients = [];
    this.availableProviders = [];
    this.modalError = '';
    this.appointmentForm.reset({
      patientId: null,
      providerId: null,
      appointmentDate: '',
      appointmentType: 'Follow-up',
      reason: '',
      status: 'Scheduled',
      notes: ''
    });
    this.modalMode = 'create';
    this.modalLoading = true;
    this.loadAppointmentOptions().subscribe({
      next: options => {
        this.modalLoading = false;
        this.setAppointmentOptions(options);
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error,
          'Patients and providers for the selected facility could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openEdit(appointment: AppointmentRecord): void {
    this.openAppointmentModal('edit', appointment);
  }

  openView(appointment: AppointmentRecord): void {
    this.modalMode = 'view';
    this.selectedAppointment = appointment;
    this.modalLoading = true;
    this.modalError = '';
    this.getAppointment(appointment.appointmentId).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Appointment details could not be loaded.';
        } else {
          this.selectedAppointment = response.data;
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Appointment details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  openDelete(appointment: AppointmentRecord): void {
    this.selectedAppointment = appointment;
    this.modalError = '';
    this.modalMode = 'delete';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedAppointment = null;
  }

  saveAppointment(): void {
    if (this.appointmentForm.invalid || this.saving) {
      this.appointmentForm.markAllAsTouched();
      return;
    }

    const values = this.appointmentForm.getRawValue();
    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: Number(values.patientId),
      providerId: Number(values.providerId),
      appointmentDate: values.appointmentDate,
      appointmentType: String(values.appointmentType).trim(),
      reason: String(values.reason).trim(),
      status: String(values.status),
      notes: String(values.notes ?? '').trim()
    };

    const isEditing = this.modalMode === 'edit';
    const appointmentId = this.selectedAppointment?.appointmentId;
    if (isEditing && !appointmentId) {
      this.modalError = 'The appointment ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<AppointmentRecord>>(
        `${API_ROOT}/appointments/${appointmentId}`,
        request
      )
      : this.http.post<ApiResponse<AppointmentRecord>>(`${API_ROOT}/appointments`, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The appointment could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (isEditing
          ? 'Appointment updated successfully.'
          : 'Appointment created successfully.'));
        this.loadAppointments();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The appointment could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmCancel(): void {
    if (!this.selectedAppointment || this.saving) return;

    const appointment = this.selectedAppointment;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<AppointmentRecord>>(
      `${API_ROOT}/appointments/${appointment.appointmentId}`,
      { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The appointment could not be cancelled.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Appointment cancelled successfully.');
        this.loadAppointments();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The appointment could not be cancelled.');
        this.changeDetector.detectChanges();
      }
    });
  }

  displayDate(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
  }

  dateTimeInputValue(value?: string | null): string {
    return value ? value.slice(0, 16) : '';
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private openAppointmentModal(mode: 'edit', appointment: AppointmentRecord): void {
    this.modalMode = mode;
    this.selectedAppointment = appointment;
    this.modalLoading = true;
    this.modalError = '';

    forkJoin({
      options: this.loadAppointmentOptions(),
      appointment: this.getAppointment(appointment.appointmentId)
    }).subscribe({
      next: result => {
        this.modalLoading = false;
        const hasOptions = this.setAppointmentOptions(result.options);
        if (!result.appointment.success || !result.appointment.data) {
          this.modalError = result.appointment.message || 'Appointment details could not be loaded.';
        } else {
          this.selectedAppointment = result.appointment.data;
          this.populateForm(result.appointment.data);
        }
        if (!hasOptions && !this.modalError) {
          this.modalError = 'Patients and providers for the selected facility could not be loaded.';
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error,
          'Appointment details and facility options could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  private loadAppointmentOptions(): Observable<AppointmentOptions> {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    const patientRequest = this.http.post<ApiResponse<PatientList>>(
      `${API_ROOT}/patients/list`,
      { portalId, facilityId, pageNumber: 1, pageSize: 100, searchTerm: '' }
    );
    const providerParams = new HttpParams()
      .set('portalId', portalId)
      .set('facilityId', facilityId);
    const providerRequest = this.http.get<ProviderOption[]>(
      `${API_ROOT}/providers`,
      { params: providerParams }
    );
    return forkJoin({ patients: patientRequest, providers: providerRequest });
  }

  private setAppointmentOptions(options: AppointmentOptions): boolean {
    if (!options.patients.success || !options.patients.data) {
      this.modalError = options.patients.message || 'Patients for this facility could not be loaded.';
      return false;
    }

    const patientRows = options.patients.data.items ?? options.patients.data.patients ?? [];
    this.availablePatients = patientRows.filter(patient =>
      patient.isActive
      && patient.portalId === this.portalId
      && patient.facilityId === this.facilityId);
    this.availableProviders = options.providers.filter(provider =>
      provider.isActive
      && provider.portalId === this.portalId
      && provider.facilityId === this.facilityId);
    return true;
  }

  private getAppointment(appointmentId: number): Observable<ApiResponse<AppointmentRecord>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<AppointmentRecord>>(
      `${API_ROOT}/appointments/${appointmentId}`,
      { params }
    );
  }

  private populateForm(appointment: AppointmentRecord): void {
    this.appointmentForm.reset({
      patientId: appointment.patientId,
      providerId: appointment.providerId,
      appointmentDate: this.dateTimeInputValue(appointment.appointmentDate),
      appointmentType: appointment.appointmentType,
      reason: appointment.reason,
      status: appointment.status,
      notes: appointment.notes ?? ''
    });
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'Your account does not have permission to use appointments in this facility.';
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
