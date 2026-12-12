import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface PatientRecord {
  patientId: number;
  portalId: number;
  facilityId: number;
  medicalRecordNumber: string;
  firstName: string;
  lastName: string;
  middleName?: string;
  ssn?: string;
  dob?: string | null;
  gender?: string;
  race?: string;
  maritalStatus?: string;
  address?: string;
  addressLine1?: string;
  addressLine2?: string;
  city?: string;
  state?: string;
  zipCode?: string;
  postalCode?: string;
  phone?: string;
  email?: string;
  emergencyContactName?: string;
  emergencyContactPhone?: string;
  isActive: boolean;
  createdOn?: string | null;
  updatedOn?: string | null;
}

interface ApiResponse<T> {
  success: boolean;
  message?: string;
  errors?: string[];
  data?: T;
}

interface PatientList {
  items?: PatientRecord[];
  patients?: PatientRecord[];
  totalCount?: number;
  totalPages?: number;
}

type PatientModalMode = 'create' | 'edit' | 'view' | 'delete' | null;

const PATIENTS_API = `${API_BASE_URL}/patients`;

@Component({
  selector: 'app-patients',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './patients.component.html',
  styleUrl: './patients.component.css'
})
export class PatientsComponent implements OnInit {
  patients: PatientRecord[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: PatientModalMode = null;
  selectedPatient: PatientRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly patientForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('patients', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('patients', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('patients', 'delete', this.portalId); }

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
    this.patientForm = this.formBuilder.group({
      medicalRecordNumber: ['', [Validators.required, Validators.maxLength(50)]],
      firstName: ['', [Validators.required, Validators.maxLength(100)]],
      middleName: ['', Validators.maxLength(100)],
      lastName: ['', [Validators.required, Validators.maxLength(100)]],
      ssn: ['', [Validators.maxLength(4), Validators.pattern(/^\d{4}$/)]],
      dob: [''],
      gender: ['', Validators.maxLength(30)],
      race: ['', Validators.maxLength(60)],
      maritalStatus: ['', Validators.maxLength(30)],
      addressLine1: ['', Validators.maxLength(200)],
      addressLine2: ['', Validators.maxLength(200)],
      city: ['', Validators.maxLength(100)],
      state: ['', Validators.maxLength(100)],
      postalCode: ['', Validators.maxLength(20)],
      phone: ['', Validators.maxLength(30)],
      email: ['', [Validators.email, Validators.maxLength(200)]],
      emergencyContactName: ['', Validators.maxLength(150)],
      emergencyContactPhone: ['', Validators.maxLength(30)],
      isActive: [true]
    });
  }

  ngOnInit(): void {
    this.loadPatients();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadPatients(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading patients.';
      this.loading = false;
      this.changeDetector.detectChanges();
      return;
    }

    const request = {
      portalId,
      facilityId,
      pageNumber: this.pageNumber,
      pageSize: this.pageSize,
      searchTerm: this.searchTerm.trim()
    };

    this.http.post<ApiResponse<PatientList>>(`${PATIENTS_API}/list`, request).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The patient list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.patients = response.data?.items ?? response.data?.patients ?? [];
        this.totalCount = response.data?.totalCount ?? this.patients.length;
        this.totalPages = response.data?.totalPages
          ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = error.status === 403
          ? 'Your account does not have permission to view patients in this facility.'
          : error.status === 401
            ? 'Your session has expired. Please sign in again.'
            : 'Could not load patients. Please try again.';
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
    this.loadPatients();
  }

  openCreate(): void {
    this.selectedPatient = null;
    this.modalLoading = false;
    this.modalError = '';
    this.patientForm.reset({
      medicalRecordNumber: '',
      firstName: '',
      middleName: '',
      lastName: '',
      ssn: '',
      dob: '',
      gender: '',
      race: '',
      maritalStatus: '',
      addressLine1: '',
      addressLine2: '',
      city: '',
      state: '',
      postalCode: '',
      phone: '',
      email: '',
      emergencyContactName: '',
      emergencyContactPhone: '',
      isActive: true
    });
    this.modalMode = 'create';
  }

  openEdit(patient: PatientRecord): void {
    this.openPatientModal('edit', patient);
  }

  openView(patient: PatientRecord): void {
    this.openPatientModal('view', patient);
  }

  openDelete(patient: PatientRecord): void {
    this.selectedPatient = patient;
    this.modalError = '';
    this.modalMode = 'delete';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedPatient = null;
  }

  savePatient(): void {
    if (this.patientForm.invalid || this.saving) {
      this.patientForm.markAllAsTouched();
      return;
    }

    const values = this.patientForm.getRawValue();
    const patient = {
      patientId: this.modalMode === 'edit' ? this.selectedPatient?.patientId ?? 0 : 0,
      portalId: this.portalId,
      facilityId: this.facilityId,
      medicalRecordNumber: values.medicalRecordNumber?.trim() ?? '',
      firstName: values.firstName?.trim() ?? '',
      middleName: values.middleName?.trim() ?? '',
      lastName: values.lastName?.trim() ?? '',
      ssn: values.ssn ?? '',
      dob: values.dob || null,
      gender: values.gender ?? '',
      race: values.race ?? '',
      maritalStatus: values.maritalStatus ?? '',
      addressLine1: values.addressLine1?.trim() ?? '',
      addressLine2: values.addressLine2?.trim() ?? '',
      city: values.city?.trim() ?? '',
      state: values.state?.trim() ?? '',
      postalCode: values.postalCode?.trim() ?? '',
      phone: values.phone?.trim() ?? '',
      email: values.email?.trim() ?? '',
      emergencyContactName: values.emergencyContactName?.trim() ?? '',
      emergencyContactPhone: values.emergencyContactPhone?.trim() ?? '',
      isActive: values.isActive ?? true
    };

    this.saving = true;
    this.modalError = '';
    const request = this.modalMode === 'edit'
      ? this.http.put<ApiResponse<PatientRecord>>(
        `${PATIENTS_API}/${patient.patientId}`,
        patient
      )
      : this.http.post<ApiResponse<PatientRecord>>(PATIENTS_API, patient);

    request.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The patient could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        const wasEditing = this.modalMode === 'edit';
        this.closeModal();
        if (!wasEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (wasEditing
          ? 'Patient details updated successfully.'
          : 'Patient created successfully.'));
        this.loadPatients();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The patient could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmDelete(): void {
    if (!this.selectedPatient || this.saving) return;

    const patient = this.selectedPatient;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<PatientRecord>>(
      `${PATIENTS_API}/${patient.patientId}`,
      { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The patient could not be deactivated.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Patient deactivated successfully. The record remains available in history.');
        if (this.patients.length === 1 && this.pageNumber > 1) this.pageNumber--;
        this.loadPatients();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The patient could not be deactivated.');
        this.changeDetector.detectChanges();
      }
    });
  }

  displayDate(value?: string | null): string {
    return value ? value.slice(0, 10) : 'Not provided';
  }

  displayValue(value?: string | null): string {
    return value?.trim() || 'Not provided';
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private openPatientModal(mode: 'edit' | 'view', patient: PatientRecord): void {
    this.modalMode = mode;
    this.selectedPatient = patient;
    this.modalLoading = true;
    this.modalError = '';

    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.http.get<ApiResponse<PatientRecord>>(
      `${PATIENTS_API}/${patient.patientId}`,
      { params }
    ).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Patient details could not be loaded.';
          this.changeDetector.detectChanges();
          return;
        }

        this.selectedPatient = response.data;
        if (mode === 'edit') this.populateForm(response.data);
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Patient details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  private populateForm(patient: PatientRecord): void {
    this.patientForm.reset({
      medicalRecordNumber: patient.medicalRecordNumber ?? '',
      firstName: patient.firstName ?? '',
      middleName: patient.middleName ?? '',
      lastName: patient.lastName ?? '',
      ssn: patient.ssn?.replace(/\D/g, '').slice(-4) ?? '',
      dob: patient.dob?.slice(0, 10) ?? '',
      gender: patient.gender ?? '',
      race: patient.race ?? '',
      maritalStatus: patient.maritalStatus ?? '',
      addressLine1: patient.addressLine1 ?? patient.address ?? '',
      addressLine2: patient.addressLine2 ?? '',
      city: patient.city ?? '',
      state: patient.state ?? '',
      postalCode: patient.postalCode ?? patient.zipCode ?? '',
      phone: patient.phone ?? '',
      email: patient.email ?? '',
      emergencyContactName: patient.emergencyContactName ?? '',
      emergencyContactPhone: patient.emergencyContactPhone ?? '',
      isActive: patient.isActive
    });
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'Your account is not permitted to perform this action.';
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
