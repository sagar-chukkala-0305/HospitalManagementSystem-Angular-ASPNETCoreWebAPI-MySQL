import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../constants';

const API_URL = API_BASE_URL;

export interface Patient {
  patientId: number;
  facilityId: number;
  medicalRecordNumber: string;
  firstName: string;
  lastName: string;
  fullName: string;
  dateOfBirth?: string;
  gender: string;
  phone: string;
  email: string;
  addressLine1?: string;
  addressLine2?: string;
  city: string;
  state?: string;
  postalCode?: string;
  isActive: boolean;
  createdOn: string;
  updatedOn?: string;
}

@Injectable({
  providedIn: 'root'
})
export class PatientService {
  constructor(private http: HttpClient) {}

  getPatients(facilityId: number, page: number = 1, pageSize: number = 20, search?: string): Observable<any> {
    const body: any = { facilityId, pageNumber: page, pageSize, search };
    return this.http.post<any>(`${API_URL}/patients/list`, body);
  }

  createPatient(patient: any): Observable<any> {
    return this.http.post(`${API_URL}/patients`, patient);
  }

  updatePatient(patient: Patient): Observable<any> {
    return this.http.put(`${API_URL}/patients/${patient.patientId}`, patient);
  }

  deletePatient(patientId: number): Observable<any> {
    return this.http.delete(`${API_URL}/patients/${patientId}`);
  }

  getPatientById(patientId: number): Observable<any> {
    return this.http.get(`${API_URL}/patients/${patientId}`);
  }
}