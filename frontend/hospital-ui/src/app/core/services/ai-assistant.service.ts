import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, TimeoutError, catchError, throwError, timeout } from 'rxjs';
import { API_BASE_URL } from '../constants';

const API_ROOT = API_BASE_URL + '/ai';

export interface AiChatMessage {
  role: 'user' | 'assistant';
  content: string;
  records?: Record<string, unknown>[];
  totalCount?: number;
  resource?: string;
}

export interface AiDocument {
  documentId: string;
  fileName: string;
}

export interface AiActionRequest {
  resource: string;
  action: 'create' | 'update' | 'delete';
  portalId: number;
  facilityId: number;
  recordId?: number;
  fields?: Record<string, unknown>;
}

export interface AiActionPreview {
  actionId: string;
  resource: string;
  action: string;
  recordId: number | null;
  fields: Record<string, unknown> | null;
  expiresAt: string;
}

@Injectable({ providedIn: 'root' })
export class AiAssistantService {
  constructor(private readonly http: HttpClient) {}

  chat(
    messages: AiChatMessage[],
    portalId: number,
    facilityId: number
  ): Observable<{ answer: string; records?: Record<string, unknown>[]; totalCount?: number; resource?: string }> {
    return this.http.post<{
      answer: string;
      records?: Record<string, unknown>[];
      totalCount?: number;
      resource?: string;
    }>(`${API_ROOT}/chat`, { messages, portalId, facilityId }).pipe(
      timeout({ first: 30_000 }),
      catchError(error => error instanceof TimeoutError
        ? throwError(() => new Error('Hospital data search timed out. Check the API and database, then try again.'))
        : throwError(() => error))
    );
  }

  previewAction(request: AiActionRequest): Observable<AiActionPreview> {
    return this.http.post<AiActionPreview>(`${API_ROOT}/actions/preview`, request);
  }

  confirmAction(actionId: string): Observable<{ message: string; recordId: number | null }> {
    return this.http.post<{ message: string; recordId: number | null }>(
      `${API_ROOT}/actions/${encodeURIComponent(actionId)}/confirm`,
      {}
    );
  }

  transcribe(audio: Blob): Observable<{ transcript: string }> {
    const formData = new FormData();
    formData.append('file', audio, 'voice-message.webm');
    return this.http.post<{ transcript: string }>(`${API_ROOT}/transcribe`, formData);
  }

  listDocuments(): Observable<AiDocument[]> {
    return this.http.get<AiDocument[]>(`${API_ROOT}/documents`);
  }

  uploadDocument(file: File): Observable<{ documentId: string; fileName: string; chunkCount: number }> {
    const formData = new FormData();
    formData.append('file', file);
    return this.http.post<{ documentId: string; fileName: string; chunkCount: number }>(
      `${API_ROOT}/documents`,
      formData
    );
  }

  deleteDocument(documentId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROOT}/documents/${encodeURIComponent(documentId)}`);
  }

  askDocuments(question: string): Observable<{ answer: string }> {
    return this.http.post<{ answer: string }>(`${API_ROOT}/documents/ask`, { question });
  }

  generateVideo(prompt: string): Observable<{ videoId: string; downloadUrl: string | null }> {
    return this.http.post<{ videoId: string; downloadUrl: string | null }>(
      `${API_ROOT}/videos`,
      { prompt }
    );
  }

  generateImage(prompt: string): Observable<{ dataUrl: string }> {
    return this.http.post<{ dataUrl: string }>(`${API_ROOT}/images`, { prompt });
  }

  downloadVideo(videoId: string): Observable<Blob> {
    return this.http.get(`${API_ROOT}/videos/${encodeURIComponent(videoId)}`, {
      responseType: 'blob'
    });
  }
}
