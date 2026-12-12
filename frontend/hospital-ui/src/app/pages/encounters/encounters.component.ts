import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable, of, range } from 'rxjs';
import { concatMap, map, switchMap, toArray } from 'rxjs/operators';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface EncounterRecord {
  encounterId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  patientId: number;
  patientName: string;
  providerId: number;
  providerName: string;
  appointmentId: number | null;
  appointmentDate?: string | null;
  encounterDate: string;
  chiefComplaint: string;
  diagnosis: string;
  clinicalNotes: string;
  status: string;
  createdOn: string;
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

interface AppointmentOption {
  appointmentId: number;
  patientId: number;
  patientName: string;
  providerId: number;
  providerName: string;
  appointmentDate: string;
  status: string;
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

interface EncounterList {
  items: EncounterRecord[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

interface AppointmentList {
  items: AppointmentOption[];
  totalPages: number;
}

interface EncounterOptions {
  patients: ApiResponse<PatientList>;
  providers: ProviderOption[];
  appointments: ApiResponse<AppointmentOption[]>;
}

type EncounterModalMode = 'create' | 'edit' | 'view' | 'void' | null;

const API_ROOT = API_BASE_URL;

@Component({
  selector: 'app-encounters',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './encounters.component.html',
  styleUrl: '../appointments/appointments.component.css'
})
export class EncountersComponent implements OnInit {
  encounters: EncounterRecord[] = [];
  availablePatients: PatientOption[] = [];
  availableProviders: ProviderOption[] = [];
  availableAppointments: AppointmentOption[] = [];
  private allAppointments: AppointmentOption[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: EncounterModalMode = null;
  selectedEncounter: EncounterRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly encounterForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('encounters', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('encounters', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('encounters', 'delete', this.portalId); }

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
    this.encounterForm = this.formBuilder.group({
      patientId: [null, Validators.required],
      providerId: [null, Validators.required],
      appointmentId: [null],
      encounterDate: ['', Validators.required],
      chiefComplaint: ['', [Validators.required, Validators.maxLength(500)]],
      diagnosis: ['', Validators.maxLength(10000)],
      clinicalNotes: ['', Validators.maxLength(20000)],
      status: ['Open', Validators.required]
    });
  }

  ngOnInit(): void {
    this.loadEncounters();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadEncounters(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading encounters.';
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

    this.http.get<ApiResponse<EncounterList>>(`${API_ROOT}/encounters`, { params }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The encounter list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.encounters = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.encounters.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load encounters. Please try again.');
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
    this.loadEncounters();
  }

  canModify(encounter: EncounterRecord): boolean {
    return encounter.status.toLowerCase() !== 'voided';
  }

  openCreate(): void {
    this.selectedEncounter = null;
    this.availablePatients = [];
    this.availableProviders = [];
    this.availableAppointments = [];
    this.allAppointments = [];
    this.modalError = '';
    this.encounterForm.reset({
      patientId: null,
      providerId: null,
      appointmentId: null,
      encounterDate: '',
      chiefComplaint: '',
      diagnosis: '',
      clinicalNotes: '',
      status: 'Open'
    });
    this.modalMode = 'create';
    this.modalLoading = true;
    this.loadEncounterOptions().subscribe({
      next: options => {
        this.modalLoading = false;
        this.setEncounterOptions(options);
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

  openEdit(encounter: EncounterRecord): void {
    this.openEncounterModal('edit', encounter);
  }

  openView(encounter: EncounterRecord): void {
    this.modalMode = 'view';
    this.selectedEncounter = encounter;
    this.modalLoading = true;
    this.modalError = '';
    this.getEncounter(encounter.encounterId).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Encounter details could not be loaded.';
        } else {
          this.selectedEncounter = response.data;
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Encounter details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  openVoid(encounter: EncounterRecord): void {
    this.selectedEncounter = encounter;
    this.modalError = '';
    this.modalMode = 'void';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedEncounter = null;
  }

  onPatientChanged(): void {
    this.updateAvailableAppointments(true);
  }

  onProviderChanged(): void {
    this.updateAvailableAppointments(true);
  }

  onAppointmentChanged(): void {
    const appointmentId = Number(this.encounterForm.get('appointmentId')?.value);
    const appointment = this.allAppointments.find(item => item.appointmentId === appointmentId);
    if (!appointment) {
      this.updateAvailableAppointments(false);
      return;
    }

    if (!this.availablePatients.some(patient => patient.patientId === appointment.patientId)) {
      this.availablePatients.push({
        patientId: appointment.patientId,
        portalId: this.portalId,
        facilityId: this.facilityId,
        medicalRecordNumber: 'Linked appointment',
        firstName: appointment.patientName,
        lastName: '',
        isActive: true
      });
    }
    if (!this.availableProviders.some(provider => provider.providerId === appointment.providerId)) {
      this.availableProviders.push({
        providerId: appointment.providerId,
        portalId: this.portalId,
        facilityId: this.facilityId,
        firstName: appointment.providerName,
        lastName: '',
        specialty: 'Linked appointment',
        isActive: true
      });
    }

    this.encounterForm.patchValue({
      patientId: appointment.patientId,
      providerId: appointment.providerId
    });
    this.updateAvailableAppointments(false);
  }

  saveEncounter(): void {
    if (this.encounterForm.invalid || this.saving) {
      this.encounterForm.markAllAsTouched();
      return;
    }

    const values = this.encounterForm.getRawValue();
    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: Number(values.patientId),
      providerId: Number(values.providerId),
      appointmentId: values.appointmentId ? Number(values.appointmentId) : null,
      encounterDate: values.encounterDate,
      chiefComplaint: String(values.chiefComplaint).trim(),
      diagnosis: String(values.diagnosis ?? '').trim(),
      clinicalNotes: String(values.clinicalNotes ?? '').trim(),
      status: String(values.status)
    };

    const isEditing = this.modalMode === 'edit';
    const encounterId = this.selectedEncounter?.encounterId;
    if (isEditing && !encounterId) {
      this.modalError = 'The encounter ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<EncounterRecord>>(
        `${API_ROOT}/encounters/${encounterId}`,
        request
      )
      : this.http.post<ApiResponse<EncounterRecord>>(`${API_ROOT}/encounters`, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The encounter could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (isEditing
          ? 'Encounter updated successfully.'
          : 'Encounter created successfully.'));
        this.loadEncounters();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The encounter could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmVoid(): void {
    if (!this.selectedEncounter || this.saving) return;

    const encounter = this.selectedEncounter;
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<EncounterRecord>>(
      `${API_ROOT}/encounters/${encounter.encounterId}`,
      { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The encounter could not be voided.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Encounter voided successfully.');
        this.loadEncounters();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The encounter could not be voided.');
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

  appointmentLabel(appointment: AppointmentOption): string {
    return `APT-${appointment.appointmentId} · ${appointment.patientName} · ${this.displayDate(appointment.appointmentDate)}`;
  }

  statusClass(status: string): string {
    return status.toLowerCase() === 'voided'
      ? 'cancelled'
      : status.toLowerCase().replace(' ', '-');
  }

  dismissMessage(): void {
    this.message = '';
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.closeModal();
  }

  private openEncounterModal(mode: 'edit', encounter: EncounterRecord): void {
    this.modalMode = mode;
    this.selectedEncounter = encounter;
    this.modalLoading = true;
    this.modalError = '';

    forkJoin({
      options: this.loadEncounterOptions(),
      encounter: this.getEncounter(encounter.encounterId)
    }).subscribe({
      next: result => {
        this.modalLoading = false;
        const hasOptions = this.setEncounterOptions(result.options);
        if (!result.encounter.success || !result.encounter.data) {
          this.modalError = result.encounter.message || 'Encounter details could not be loaded.';
        } else {
          this.selectedEncounter = result.encounter.data;
          this.populateForm(result.encounter.data);
          this.updateAvailableAppointments(false);
        }
        if (!hasOptions && !this.modalError) {
          this.modalError = 'Facility records could not be loaded.';
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error,
          'Encounter details and facility records could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  private loadEncounterOptions(): Observable<EncounterOptions> {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    const patients = this.http.post<ApiResponse<PatientList>>(
      `${API_ROOT}/patients/list`,
      { portalId, facilityId, pageNumber: 1, pageSize: 100, searchTerm: '' }
    );
    const params = new HttpParams()
      .set('portalId', portalId)
      .set('facilityId', facilityId);
    const providers = this.http.get<ProviderOption[]>(`${API_ROOT}/providers`, { params });
    const appointments = this.loadAllAppointments(portalId, facilityId);
    return forkJoin({ patients, providers, appointments });
  }

  private setEncounterOptions(options: EncounterOptions): boolean {
    if (!options.patients.success || !options.patients.data
      || !options.appointments.success || !options.appointments.data) {
      this.modalError = options.patients.message
        || options.appointments.message
        || 'Patients or appointments for this facility could not be loaded.';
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
    this.allAppointments = options.appointments.data
      .filter(appointment =>
        appointment.status.toLowerCase() !== 'cancelled'
        && appointment.patientId > 0);

    const current = this.selectedEncounter;
    if (current?.appointmentId
      && !this.allAppointments.some(item => item.appointmentId === current.appointmentId)) {
      this.allAppointments.push({
        appointmentId: current.appointmentId,
        patientId: current.patientId,
        patientName: current.patientName,
        providerId: current.providerId,
        providerName: current.providerName,
        appointmentDate: current.appointmentDate ?? '',
        status: 'Historical'
      });
    }
    this.updateAvailableAppointments(false);
    return true;
  }

  private updateAvailableAppointments(clearInvalidSelection: boolean): void {
    const patientId = Number(this.encounterForm.get('patientId')?.value);
    const providerId = Number(this.encounterForm.get('providerId')?.value);
    this.availableAppointments = [...this.allAppointments];
    const appointmentId = Number(this.encounterForm.get('appointmentId')?.value);
    const appointment = this.allAppointments.find(item => item.appointmentId === appointmentId);
    if (clearInvalidSelection && appointment
      && ((patientId && appointment.patientId !== patientId)
        || (providerId && appointment.providerId !== providerId))) {
      this.encounterForm.patchValue({ appointmentId: null });
    }
  }

  private loadAllAppointments(
    portalId: number,
    facilityId: number
  ): Observable<ApiResponse<AppointmentOption[]>> {
    const loadPage = (pageNumber: number) => {
      let params = new HttpParams()
        .set('portalId', portalId)
        .set('facilityId', facilityId)
        .set('pageNumber', pageNumber)
        .set('pageSize', 100);
      return this.http.get<ApiResponse<AppointmentList>>(
        `${API_ROOT}/appointments`,
        { params }
      );
    };

    return loadPage(1).pipe(
      switchMap(firstPage => {
        if (!firstPage.success || !firstPage.data) {
          return of({
            success: false,
            message: firstPage.message || 'Appointments for this facility could not be loaded.'
          });
        }

        const pageCount = Math.max(1, firstPage.data.totalPages ?? 1);
        const firstItems = firstPage.data.items ?? [];
        if (pageCount === 1) {
          return of({ success: true, data: firstItems });
        }

        return range(2, pageCount - 1).pipe(
          concatMap(pageNumber => loadPage(pageNumber)),
          toArray(),
          map(pages => {
            const items = [...firstItems];
            for (const page of pages) {
              if (!page.success || !page.data) {
                return {
                  success: false,
                  message: page.message || 'Some facility appointments could not be loaded.'
                };
              }
              items.push(...(page.data.items ?? []));
            }
            return { success: true, data: items };
          })
        );
      })
    );
  }

  private getEncounter(encounterId: number): Observable<ApiResponse<EncounterRecord>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<EncounterRecord>>(
      `${API_ROOT}/encounters/${encounterId}`,
      { params }
    );
  }

  private populateForm(encounter: EncounterRecord): void {
    this.encounterForm.reset({
      patientId: encounter.patientId,
      providerId: encounter.providerId,
      appointmentId: encounter.appointmentId,
      encounterDate: this.dateTimeInputValue(encounter.encounterDate),
      chiefComplaint: encounter.chiefComplaint,
      diagnosis: encounter.diagnosis,
      clinicalNotes: encounter.clinicalNotes,
      status: encounter.status
    });
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) return 'Your account does not have permission to use encounters in this facility.';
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
