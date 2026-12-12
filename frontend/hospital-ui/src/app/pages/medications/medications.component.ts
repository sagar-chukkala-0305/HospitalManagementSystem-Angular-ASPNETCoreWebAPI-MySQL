import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface MedicationRecord {
  medicationId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  patientId: number;
  patientName: string;
  providerId: number | null;
  providerName: string;
  medicationName: string;
  strength: string;
  dosageForm: string;
  dose: string;
  route: string;
  frequency: string;
  startDate?: string | null;
  endDate?: string | null;
  status: string;
  createdOn: string;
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

interface MedicationList {
  items: MedicationRecord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

interface MedicationOptions {
  patients: ApiResponse<PatientList>;
  providers: ProviderOption[];
}

type MedicationModalMode = 'create' | 'edit' | 'view' | 'delete' | null;

const API_ROOT = API_BASE_URL;

@Component({
  selector: 'app-medications',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './medications.component.html',
  styleUrl: '../appointments/appointments.component.css'
})
export class MedicationsComponent implements OnInit {
  medications: MedicationRecord[] = [];
  availablePatients: PatientOption[] = [];
  availableProviders: ProviderOption[] = [];
  readonly statusOptions = ['Active', 'Discontinued', 'Completed', 'On Hold'];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: MedicationModalMode = null;
  selectedMedication: MedicationRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly medicationForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('medications', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('medications', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('medications', 'delete', this.portalId); }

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
    this.medicationForm = this.formBuilder.group({
      patientId: [null, Validators.required],
      providerId: [null],
      medicationName: ['', [Validators.required, Validators.maxLength(180)]],
      strength: ['', Validators.maxLength(80)],
      dosageForm: ['', Validators.maxLength(80)],
      dose: ['', Validators.maxLength(100)],
      route: ['', Validators.maxLength(100)],
      frequency: ['', Validators.maxLength(100)],
      startDate: [''],
      endDate: [''],
      status: ['Active', [Validators.required, Validators.maxLength(40)]]
    });
  }

  ngOnInit(): void {
    this.loadMedications();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadMedications(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading medications.';
      this.loading = false;
      this.changeDetector.detectChanges();
      return;
    }

    this.http.post<ApiResponse<MedicationList>>(`${API_ROOT}/medications/list`, {
      portalId,
      facilityId,
      pageNumber: this.pageNumber,
      pageSize: this.pageSize,
      searchTerm: this.searchTerm.trim()
    }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The medication list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.medications = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.medications.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load medications. Please try again.');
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
    this.loadMedications();
  }

  openCreate(): void {
    this.selectedMedication = null;
    this.availablePatients = [];
    this.availableProviders = [];
    this.modalError = '';
    this.medicationForm.reset({
      patientId: null,
      providerId: null,
      medicationName: '',
      strength: '',
      dosageForm: '',
      dose: '',
      route: '',
      frequency: '',
      startDate: '',
      endDate: '',
      status: 'Active'
    });
    this.modalMode = 'create';
    this.modalLoading = true;
    this.loadMedicationOptions().subscribe({
      next: options => {
        this.modalLoading = false;
        this.setMedicationOptions(options);
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error, 'Patients and providers for this facility could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openEdit(medication: MedicationRecord): void {
    this.openMedicationModal('edit', medication);
  }

  openView(medication: MedicationRecord): void {
    this.modalMode = 'view';
    this.selectedMedication = medication;
    this.modalLoading = true;
    this.modalError = '';
    this.getMedication(medication.medicationId).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Medication details could not be loaded.';
        } else {
          this.selectedMedication = response.data;
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Medication details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  openDelete(medication: MedicationRecord): void {
    this.selectedMedication = medication;
    this.modalError = '';
    this.modalMode = 'delete';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedMedication = null;
  }

  saveMedication(): void {
    if (this.medicationForm.invalid || this.saving) {
      this.medicationForm.markAllAsTouched();
      return;
    }

    const values = this.medicationForm.getRawValue();
    if (values.startDate && values.endDate && values.endDate < values.startDate) {
      this.modalError = 'The end date cannot be before the start date.';
      return;
    }

    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: Number(values.patientId),
      providerId: values.providerId ? Number(values.providerId) : null,
      medicationName: String(values.medicationName).trim(),
      strength: String(values.strength ?? '').trim(),
      dosageForm: String(values.dosageForm ?? '').trim(),
      dose: String(values.dose ?? '').trim(),
      route: String(values.route ?? '').trim(),
      frequency: String(values.frequency ?? '').trim(),
      startDate: values.startDate || null,
      endDate: values.endDate || null,
      status: String(values.status).trim()
    };
    const isEditing = this.modalMode === 'edit';
    const medicationId = this.selectedMedication?.medicationId;
    if (isEditing && !medicationId) {
      this.modalError = 'The medication ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<MedicationRecord>>(
        `${API_ROOT}/medications/${medicationId}`, request
      )
      : this.http.post<ApiResponse<MedicationRecord>>(`${API_ROOT}/medications`, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The medication could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (
          isEditing ? 'Medication updated successfully.' : 'Medication created successfully.'
        ));
        this.loadMedications();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The medication could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmDiscontinue(): void {
    if (!this.selectedMedication || this.saving) return;

    const medication = this.selectedMedication;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<MedicationRecord>>(
      `${API_ROOT}/medications/${medication.medicationId}`,
      { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The medication could not be discontinued.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Medication discontinued successfully.');
        this.loadMedications();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The medication could not be discontinued.');
        this.changeDetector.detectChanges();
      }
    });
  }

  displayDate(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString();
  }

  displayDateTime(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
  }

  statusClass(status: string): string {
    const normalized = status.toLowerCase();
    if (normalized === 'active') return 'scheduled';
    if (normalized === 'discontinued' || normalized === 'cancelled') return 'cancelled';
    if (normalized === 'completed') return 'completed';
    return 'scheduled';
  }

  canDiscontinue(medication: MedicationRecord): boolean {
    return medication.status.toLowerCase() !== 'discontinued';
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private openMedicationModal(
    mode: 'edit',
    medication: MedicationRecord
  ): void {
    this.modalMode = mode;
    this.selectedMedication = medication;
    this.modalLoading = true;
    this.modalError = '';
    forkJoin({
      options: this.loadMedicationOptions(),
      medication: this.getMedication(medication.medicationId)
    }).subscribe({
      next: result => {
        this.modalLoading = false;
        if (!result.medication.success || !result.medication.data) {
          this.modalError = result.medication.message || 'Medication details could not be loaded.';
        } else {
          this.selectedMedication = result.medication.data;
          const optionsLoaded = this.setMedicationOptions(result.options, result.medication.data);
          this.populateForm(result.medication.data);
          if (!optionsLoaded) {
            this.modalError = 'Patients and providers for this facility could not be loaded.';
          }
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error, 'Medication details and facility options could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  private loadMedicationOptions(): Observable<MedicationOptions> {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    const patients = this.http.post<ApiResponse<PatientList>>(
      `${API_ROOT}/patients/list`,
      { portalId, facilityId, pageNumber: 1, pageSize: 100, searchTerm: '' }
    );
    const params = new HttpParams()
      .set('portalId', portalId)
      .set('facilityId', facilityId);
    const providers = this.http.get<ProviderOption[]>(
      `${API_ROOT}/providers`, { params }
    );
    return forkJoin({ patients, providers });
  }

  private setMedicationOptions(
    options: MedicationOptions,
    currentMedication?: MedicationRecord
  ): boolean {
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

    if (currentMedication
      && !this.availablePatients.some(patient => patient.patientId === currentMedication.patientId)) {
      this.availablePatients.push({
        patientId: currentMedication.patientId,
        portalId: currentMedication.portalId,
        facilityId: currentMedication.facilityId,
        medicalRecordNumber: 'Existing patient',
        firstName: currentMedication.patientName,
        lastName: '',
        isActive: false
      });
    }
    if (currentMedication?.providerId
      && !this.availableProviders.some(provider =>
        provider.providerId === currentMedication.providerId)) {
      this.availableProviders.push({
        providerId: currentMedication.providerId,
        portalId: currentMedication.portalId,
        facilityId: currentMedication.facilityId,
        firstName: currentMedication.providerName,
        lastName: '',
        isActive: false
      });
    }
    return true;
  }

  private getMedication(medicationId: number): Observable<ApiResponse<MedicationRecord>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<MedicationRecord>>(
      `${API_ROOT}/medications/${medicationId}`, { params }
    );
  }

  private populateForm(medication: MedicationRecord): void {
    this.medicationForm.reset({
      patientId: medication.patientId,
      providerId: medication.providerId,
      medicationName: medication.medicationName,
      strength: medication.strength ?? '',
      dosageForm: medication.dosageForm ?? '',
      dose: medication.dose ?? '',
      route: medication.route ?? '',
      frequency: medication.frequency ?? '',
      startDate: medication.startDate?.slice(0, 10) ?? '',
      endDate: medication.endDate?.slice(0, 10) ?? '',
      status: medication.status
    });
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'Your account does not have permission to manage medications in this facility.';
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
