import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { ChangeDetectorRef, Component, HostListener, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin, Observable } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { API_BASE_URL } from '../../core/constants';

interface BillRecord {
  billId: number;
  portalId: number;
  facilityId: number;
  facilityName: string;
  patientId: number;
  patientName: string;
  encounterId: number | null;
  encounterDate: string | null;
  providerName: string | null;
  appointmentId: number | null;
  appointmentDate: string | null;
  billNumber: string;
  billDate: string;
  subtotal: number;
  taxAmount: number;
  discountAmount: number;
  totalAmount: number;
  amountPaid: number;
  balanceAmount: number;
  status: string;
}

interface BillingOption {
  id: number;
  label: string;
  patientId?: number | null;
}

interface BillingOptions {
  patients: BillingOption[];
  encounters: BillingOption[];
}

interface BillingList {
  items: BillRecord[];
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

type BillingModalMode = 'create' | 'edit' | 'view' | 'cancel' | null;

const API_ROOT = API_BASE_URL;

@Component({
  selector: 'app-billing',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './billing.component.html',
  styleUrl: '../appointments/appointments.component.css'
})
export class BillingComponent implements OnInit {
  bills: BillRecord[] = [];
  patients: BillingOption[] = [];
  encounters: BillingOption[] = [];
  loading = true;
  error = '';
  searchTerm = '';
  totalCount = 0;
  pageNumber = 1;
  readonly pageSize = 50;
  totalPages = 0;
  modalMode: BillingModalMode = null;
  selectedBill: BillRecord | null = null;
  modalLoading = false;
  saving = false;
  modalError = '';
  message = '';

  readonly billingForm: FormGroup;

  get canCreate(): boolean { return this.authService.hasPermission('bills', 'create', this.portalId); }
  get canUpdate(): boolean { return this.authService.hasPermission('bills', 'update', this.portalId); }
  get canDelete(): boolean { return this.authService.hasPermission('bills', 'delete', this.portalId); }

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
    this.billingForm = this.formBuilder.group({
      patientId: [null, Validators.required],
      encounterId: [null],
      billNumber: ['', [Validators.required, Validators.maxLength(50)]],
      billDate: ['', Validators.required],
      subtotal: [0, [Validators.required, Validators.min(0)]],
      taxAmount: [0, [Validators.required, Validators.min(0)]],
      discountAmount: [0, [Validators.required, Validators.min(0)]],
      amountPaid: [0, [Validators.required, Validators.min(0)]],
      status: ['Pending', Validators.required]
    });
  }

  ngOnInit(): void {
    this.loadBills();
  }

  @HostListener('document:keydown.escape')
  closeOnEscape(): void {
    if (!this.saving) this.closeModal();
  }

  loadBills(): void {
    const portalId = this.portalId;
    const facilityId = this.facilityId;
    this.loading = true;
    this.error = '';
    if (!Number.isSafeInteger(portalId) || portalId < 1
      || !Number.isSafeInteger(facilityId) || facilityId < 1) {
      this.error = 'Select a portal and facility before loading billing records.';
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

    this.http.get<ApiResponse<BillingList>>(`${API_ROOT}/billing`, { params }).subscribe({
      next: response => {
        if (!response.success || !response.data) {
          this.error = response.message || 'The billing list could not be loaded.';
          this.loading = false;
          this.changeDetector.detectChanges();
          return;
        }

        this.bills = response.data.items ?? [];
        this.totalCount = response.data.totalCount ?? this.bills.length;
        this.totalPages = response.data.totalPages ?? Math.ceil(this.totalCount / this.pageSize);
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.error = this.getErrorMessage(error, 'Could not load billing records. Please try again.');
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
    this.loadBills();
  }

  canModify(bill: BillRecord): boolean {
    const status = bill.status.toLowerCase();
    return bill.amountPaid === 0 && status !== 'cancelled' && status !== 'paid';
  }

  openCreate(): void {
    this.selectedBill = null;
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
          error, 'Patients and encounters for this facility could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openEdit(bill: BillRecord): void {
    this.modalMode = 'edit';
    this.selectedBill = bill;
    this.modalLoading = true;
    this.modalError = '';
    forkJoin({
      options: this.loadOptions(),
      bill: this.getBill(bill.billId)
    }).subscribe({
      next: result => {
        this.modalLoading = false;
        this.setOptions(result.options);
        if (!result.bill.success || !result.bill.data) {
          this.modalError = result.bill.message || 'Bill details could not be loaded.';
        } else {
          this.selectedBill = result.bill.data;
          this.preserveExistingSelections(result.bill.data);
          this.populateForm(result.bill.data);
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(
          error, 'Bill details and facility options could not be loaded.'
        );
        this.changeDetector.detectChanges();
      }
    });
  }

  openView(bill: BillRecord): void {
    this.modalMode = 'view';
    this.selectedBill = bill;
    this.modalLoading = true;
    this.modalError = '';
    this.getBill(bill.billId).subscribe({
      next: response => {
        this.modalLoading = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'Bill details could not be loaded.';
        } else {
          this.selectedBill = response.data;
        }
        this.changeDetector.detectChanges();
      },
      error: (error: HttpErrorResponse) => {
        this.modalLoading = false;
        this.modalError = this.getErrorMessage(error, 'Bill details could not be loaded.');
        this.changeDetector.detectChanges();
      }
    });
  }

  openCancel(bill: BillRecord): void {
    this.selectedBill = bill;
    this.modalError = '';
    this.modalMode = 'cancel';
  }

  closeModal(): void {
    if (this.saving) return;
    this.modalMode = null;
    this.modalLoading = false;
    this.modalError = '';
    this.selectedBill = null;
  }

  saveBill(): void {
    if (this.billingForm.invalid || this.saving) {
      this.billingForm.markAllAsTouched();
      return;
    }

    const values = this.billingForm.getRawValue();
    const request = {
      portalId: this.portalId,
      facilityId: this.facilityId,
      patientId: Number(values.patientId),
      encounterId: values.encounterId ? Number(values.encounterId) : null,
      billNumber: String(values.billNumber).trim(),
      billDate: values.billDate,
      subtotal: Number(values.subtotal),
      taxAmount: Number(values.taxAmount),
      discountAmount: Number(values.discountAmount),
      amountPaid: Number(values.amountPaid),
      status: String(values.status)
    };

    const isEditing = this.modalMode === 'edit';
    const billId = this.selectedBill?.billId;
    if (isEditing && !billId) {
      this.modalError = 'The bill ID is missing. Close this dialog and try again.';
      return;
    }

    this.saving = true;
    this.modalError = '';
    const saveRequest = isEditing
      ? this.http.put<ApiResponse<BillRecord>>(`${API_ROOT}/billing/${billId}`, request)
      : this.http.post<ApiResponse<BillRecord>>(`${API_ROOT}/billing`, request);

    saveRequest.subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The bill could not be saved.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        if (!isEditing) {
          this.searchTerm = '';
          this.pageNumber = 1;
        }
        this.showMessage(response.message || (isEditing
          ? 'Bill updated successfully.'
          : 'Bill created successfully.'));
        this.loadBills();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The bill could not be saved.');
        this.changeDetector.detectChanges();
      }
    });
  }

  confirmCancel(): void {
    if (!this.selectedBill || this.saving) return;

    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    this.saving = true;
    this.modalError = '';
    this.http.delete<ApiResponse<BillRecord>>(
      `${API_ROOT}/billing/${this.selectedBill.billId}`, { params }
    ).subscribe({
      next: response => {
        this.saving = false;
        if (!response.success || !response.data) {
          this.modalError = response.message || 'The bill could not be cancelled.';
          this.changeDetector.detectChanges();
          return;
        }

        this.closeModal();
        this.showMessage(response.message || 'Bill cancelled successfully.');
        this.loadBills();
      },
      error: (error: HttpErrorResponse) => {
        this.saving = false;
        this.modalError = this.getErrorMessage(error, 'The bill could not be cancelled.');
        this.changeDetector.detectChanges();
      }
    });
  }

  onPatientChanged(): void {
    const selectedEncounterId = Number(this.billingForm.get('encounterId')?.value);
    const patientId = Number(this.billingForm.get('patientId')?.value);
    const encounter = this.encounters.find(item => item.id === selectedEncounterId);
    if (encounter && encounter.patientId !== patientId) {
      this.billingForm.patchValue({ encounterId: null });
    }
  }

  get totalAmount(): number {
    const value = this.billingForm.getRawValue();
    return Math.max(0,
      Number(value.subtotal || 0) + Number(value.taxAmount || 0) - Number(value.discountAmount || 0));
  }

  get balanceAmount(): number {
    return Math.max(0, this.totalAmount - Number(this.billingForm.get('amountPaid')?.value || 0));
  }

  displayDate(value?: string | null): string {
    if (!value) return 'Not provided';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
  }

  dateTimeInputValue(value?: string | null): string {
    return value ? value.slice(0, 16) : '';
  }

  currency(value: number): string {
    return Number(value || 0).toLocaleString(undefined, {
      style: 'currency',
      currency: 'USD'
    });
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

  private loadOptions(): Observable<ApiResponse<BillingOptions>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<BillingOptions>>(
      `${API_ROOT}/billing/options`, { params });
  }

  private setOptions(response: ApiResponse<BillingOptions>): void {
    if (!response.success || !response.data) {
      this.modalError = response.message || 'Billing options could not be loaded.';
      return;
    }

    this.patients = response.data.patients ?? [];
    this.encounters = response.data.encounters ?? [];
  }

  private getBill(billId: number): Observable<ApiResponse<BillRecord>> {
    const params = new HttpParams()
      .set('portalId', this.portalId)
      .set('facilityId', this.facilityId);
    return this.http.get<ApiResponse<BillRecord>>(
      `${API_ROOT}/billing/${billId}`, { params });
  }

  private resetForm(): void {
    const now = new Date();
    const localNow = new Date(now.getTime() - now.getTimezoneOffset() * 60000);
    this.billingForm.reset({
      patientId: null,
      encounterId: null,
      billNumber: `BILL-${Date.now()}`,
      billDate: localNow.toISOString().slice(0, 16),
      subtotal: 0,
      taxAmount: 0,
      discountAmount: 0,
      amountPaid: 0,
      status: 'Pending'
    });
  }

  private populateForm(bill: BillRecord): void {
    this.billingForm.reset({
      patientId: bill.patientId,
      encounterId: bill.encounterId,
      billNumber: bill.billNumber,
      billDate: this.dateTimeInputValue(bill.billDate),
      subtotal: bill.subtotal,
      taxAmount: bill.taxAmount,
      discountAmount: bill.discountAmount,
      amountPaid: bill.amountPaid,
      status: bill.status
    });
  }

  private preserveExistingSelections(bill: BillRecord): void {
    if (!this.patients.some(option => option.id === bill.patientId)) {
      this.patients = [
        ...this.patients,
        { id: bill.patientId, label: bill.patientName }
      ];
    }
    if (bill.encounterId && !this.encounters.some(option => option.id === bill.encounterId)) {
      this.encounters = [
        ...this.encounters,
        {
          id: bill.encounterId,
          label: `ENC-${bill.encounterId} — previously linked encounter`,
          patientId: bill.patientId
        }
      ];
    }
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    if (error.status === 401) return 'Your session has expired. Please sign in again.';
    if (error.status === 403) {
      return 'Your account does not have permission to manage billing records in this facility.';
    }
    return error.error?.message || error.error?.title || fallback;
  }

  private showMessage(message: string): void {
    this.message = message;
    this.changeDetector.detectChanges();
  }
}
