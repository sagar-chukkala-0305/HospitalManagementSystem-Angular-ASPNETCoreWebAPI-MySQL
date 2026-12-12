import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, OnDestroy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import {
  AiAssistantService,
  AiActionPreview,
  AiChatMessage,
  AiDocument
} from '../../core/services/ai-assistant.service';

@Component({
  selector: 'app-ai-assistant',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './ai-assistant.component.html',
  styleUrl: './ai-assistant.component.css'
})
export class AiAssistantComponent implements OnDestroy {
  readonly messages: AiChatMessage[] = [{
    role: 'assistant',
    content: 'Hello! I can search records in your selected facility. Try “How many patients?” or “Show today’s appointments.”'
  }];
  readonly chatNotice = 'AI-generated content can be inaccurate. This assistant is not for diagnosis or treatment.';

  draft = '';
  documentQuestion = '';
  documentAnswer = '';
  videoPrompt = '';
  videoUrl: string | null = null;
  imagePrompt = '';
  imageUrl: string | null = null;
  documents: AiDocument[] = [];
  documentsLoaded = false;
  isLoadingDocuments = false;
  pendingAction: AiActionPreview | null = null;
  errorMessage = '';
  documentError = '';
  isSending = false;
  isRecording = false;
  isTranscribing = false;
  isUploading = false;
  isAskingDocuments = false;
  isGeneratingVideo = false;
  isGeneratingImage = false;
  private recorder: MediaRecorder | null = null;
  private mediaStream: MediaStream | null = null;
  private audioChunks: Blob[] = [];

  constructor(
    private readonly ai: AiAssistantService,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnDestroy(): void {
    this.stopAudioCapture();
    if ('speechSynthesis' in window) {
      window.speechSynthesis.cancel();
    }
    if (this.videoUrl) {
      URL.revokeObjectURL(this.videoUrl);
    }
  }

  async sendMessage(): Promise<void> {
    const content = this.draft.trim();
    if (!content || this.isSending) {
      return;
    }

    this.errorMessage = '';
    this.draft = '';
    this.messages.push({ role: 'user', content });
    this.isSending = true;
    try {
      const portalId = Number(localStorage.getItem('portalId'));
      const facilityId = Number(localStorage.getItem('facilityId'));
      const action = this.parseActionCommand(content);
      if (action) {
        const preview = await firstValueFrom(this.ai.previewAction({
          ...action,
          portalId,
          facilityId
        }));
        this.pendingAction = preview;
        this.messages.push({
          role: 'assistant',
          content: `Review the proposed ${preview.action} for ${preview.resource}. Confirm it below to write to the database.`
        });
      } else {
        const response = await firstValueFrom(this.ai.chat(this.messages, portalId, facilityId));
        this.messages.push({
          role: 'assistant',
          content: response.answer,
          records: response.records,
          totalCount: response.totalCount,
          resource: response.resource
        });
      }
    } catch (error) {
      this.errorMessage = this.getErrorMessage(error, 'Chat request failed.');
    } finally {
      this.isSending = false;
      this.changeDetector.detectChanges();
    }
  }

  async confirmPendingAction(): Promise<void> {
    if (!this.pendingAction || this.isSending) {
      return;
    }

    this.errorMessage = '';
    this.isSending = true;
    const actionId = this.pendingAction.actionId;
    try {
      const result = await firstValueFrom(this.ai.confirmAction(actionId));
      this.messages.push({ role: 'assistant', content: `${result.message} Record ID: ${result.recordId ?? 'unavailable'}.` });
      this.pendingAction = null;
    } catch (error) {
      this.errorMessage = this.getErrorMessage(error, 'The proposed change could not be completed.');
    } finally {
      this.isSending = false;
    }
  }

  cancelPendingAction(): void {
    this.pendingAction = null;
  }

  async toggleRecording(): Promise<void> {
    if (this.isRecording) {
      this.recorder?.stop();
      this.isRecording = false;
      return;
    }

    if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === 'undefined') {
      this.errorMessage = 'Audio recording is not supported by this browser.';
      return;
    }

    this.errorMessage = '';
    try {
      this.mediaStream = await navigator.mediaDevices.getUserMedia({ audio: true });
      this.audioChunks = [];
      const preferredType = 'audio/webm;codecs=opus';
      this.recorder = new MediaRecorder(
        this.mediaStream,
        MediaRecorder.isTypeSupported(preferredType) ? { mimeType: preferredType } : undefined
      );
      this.recorder.ondataavailable = event => {
        if (event.data.size > 0) {
          this.audioChunks.push(event.data);
        }
      };
      this.recorder.onstop = () => void this.transcribeRecording();
      this.recorder.start();
      this.isRecording = true;
    } catch {
      this.stopAudioCapture();
      this.errorMessage = 'Microphone access was not available. Check the browser permission and try again.';
    }
  }

  speak(text: string): void {
    if (!('speechSynthesis' in window)) {
      this.errorMessage = 'Text-to-speech is not supported by this browser.';
      return;
    }

    window.speechSynthesis.cancel();
    const utterance = new SpeechSynthesisUtterance(text);
    utterance.onend = () => {
      this.errorMessage = '';
    };
    utterance.onerror = () => {
      this.errorMessage = 'The browser could not play the spoken response.';
    };
    window.speechSynthesis.speak(utterance);
  }

  async uploadDocument(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) {
      return;
    }

    this.documentError = '';
    this.isUploading = true;
    try {
      await firstValueFrom(this.ai.uploadDocument(file));
      this.refreshDocuments();
    } catch (error) {
      this.documentError = this.getErrorMessage(error, 'Document upload failed.');
    } finally {
      this.isUploading = false;
      input.value = '';
    }
  }

  async askDocuments(): Promise<void> {
    const question = this.documentQuestion.trim();
    if (!question || this.isAskingDocuments) {
      return;
    }

    this.documentError = '';
    this.isAskingDocuments = true;
    try {
      const response = await firstValueFrom(this.ai.askDocuments(question));
      this.documentAnswer = response.answer;
    } catch (error) {
      this.documentError = this.getErrorMessage(error, 'Document question failed.');
    } finally {
      this.isAskingDocuments = false;
    }
  }

  async deleteDocument(documentId: string): Promise<void> {
    this.documentError = '';
    try {
      await firstValueFrom(this.ai.deleteDocument(documentId));
      this.refreshDocuments();
    } catch (error) {
      this.documentError = this.getErrorMessage(error, 'Document deletion failed.');
    }
  }

  async createVideo(): Promise<void> {
    const prompt = this.videoPrompt.trim();
    if (!prompt || this.isGeneratingVideo) {
      return;
    }

    this.errorMessage = '';
    this.isGeneratingVideo = true;
    if (this.videoUrl) {
      URL.revokeObjectURL(this.videoUrl);
      this.videoUrl = null;
    }

    try {
      const result = await firstValueFrom(this.ai.generateVideo(prompt));
      const video = await firstValueFrom(this.ai.downloadVideo(result.videoId));
      this.videoUrl = URL.createObjectURL(video);
    } catch (error) {
      this.errorMessage = this.getErrorMessage(error, 'Video generation failed.');
    } finally {
      this.isGeneratingVideo = false;
    }
  }

  async createImage(): Promise<void> {
    const prompt = this.imagePrompt.trim();
    if (!prompt || this.isGeneratingImage) {
      return;
    }

    this.errorMessage = '';
    this.isGeneratingImage = true;
    this.imageUrl = null;
    try {
      const result = await firstValueFrom(this.ai.generateImage(prompt));
      this.imageUrl = result.dataUrl;
    } catch (error) {
      this.errorMessage = this.getErrorMessage(error, 'Image generation failed.');
    } finally {
      this.isGeneratingImage = false;
    }
  }

  private async transcribeRecording(): Promise<void> {
    const blob = new Blob(this.audioChunks, { type: this.recorder?.mimeType || 'audio/webm' });
    this.stopAudioCapture();
    if (!blob.size) {
      this.errorMessage = 'No audio was recorded.';
      return;
    }

    this.isTranscribing = true;
    this.errorMessage = '';
    try {
      const response = await firstValueFrom(this.ai.transcribe(blob));
      this.draft = response.transcript;
    } catch (error) {
      this.errorMessage = this.getErrorMessage(error, 'Audio transcription failed.');
    } finally {
      this.isTranscribing = false;
    }
  }

  refreshDocuments(): void {
    if (this.isLoadingDocuments) {
      return;
    }

    this.documentError = '';
    this.isLoadingDocuments = true;
    this.ai.listDocuments().subscribe({
      next: documents => {
        this.documents = documents;
        this.documentsLoaded = true;
        this.isLoadingDocuments = false;
      },
      error: error => {
      this.documentError = error instanceof HttpErrorResponse && error.status === 502
        ? 'Document search is unavailable. Start local Qdrant at http://localhost:6333; facility chat does not depend on Qdrant.'
        : this.getErrorMessage(error, 'Could not load documents.');
      this.isLoadingDocuments = false;
      }
    });
  }

  getRecordFields(record: Record<string, unknown>): { name: string; value: string }[] {
    return Object.entries(record).map(([key, value]) => ({
      name: key.replace(/([a-z0-9])([A-Z])/g, '$1 $2'),
      value: value === null || value === undefined
      ? ''
      : typeof value === 'object'
        ? JSON.stringify(value)
        : String(value)
    }));
  }

  private stopAudioCapture(): void {
    this.mediaStream?.getTracks().forEach(track => track.stop());
    this.mediaStream = null;
    this.recorder = null;
    this.isRecording = false;
  }

  private getErrorMessage(error: unknown, fallback: string): string {
    if (error instanceof Error) {
      return error.message;
    }

    const apiMessage = (error as { error?: { detail?: string; message?: string } })?.error;
    return apiMessage?.detail ?? apiMessage?.message ?? fallback;
  }

  private parseActionCommand(content: string): {
    resource: string;
    action: 'create' | 'update' | 'delete';
    recordId?: number;
    fields?: Record<string, unknown>;
  } | null {
    const match = content.match(
      /^\s*(create|add|update|edit|delete|remove|cancel|void|discontinue)\s+(patients?|appointments?|encounters?|medications?|prescriptions?|providers?|doctors?|labs?|laboratories?|bills?|billing|pharmacy(?:\s+queue)?|laboratory\s+queue|lab\s+queue)\b\s*(\d+)?\s*(\{[\s\S]*\})?\s*$/i
    );
    if (!match) {
      return null;
    }

    const actionWord = match[1].toLowerCase();
    const action = ['create', 'add'].includes(actionWord)
      ? 'create'
      : ['update', 'edit'].includes(actionWord)
        ? 'update'
        : 'delete';
    const resourceWord = match[2].toLowerCase();
    const resource = resourceWord.startsWith('patient')
      ? 'patients'
      : resourceWord.startsWith('appointment')
        ? 'appointments'
        : resourceWord.startsWith('encounter')
          ? 'encounters'
          : resourceWord.includes('queue')
            ? resourceWord.startsWith('pharmacy') ? 'pharmacy' : 'labqueue'
            : resourceWord.startsWith('provider') || resourceWord.startsWith('doctor')
              ? 'providers'
              : resourceWord === 'lab' || resourceWord.startsWith('laboratory')
                ? 'labs'
                : resourceWord.startsWith('bill') || resourceWord === 'billing'
                  ? 'bills'
                  : 'medications';
    const recordId = match[3] ? Number(match[3]) : undefined;
    if ((action === 'update' || action === 'delete') && !recordId) {
      throw new Error('Include the record ID for an update or delete command.');
    }
    if ((action === 'create' || action === 'update') && !match[4]) {
      throw new Error('Include a JSON object with the fields to create or update.');
    }

    let fields: Record<string, unknown> | undefined;
    if (match[4]) {
      const parsed: unknown = JSON.parse(match[4]);
      if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
        throw new Error('Action fields must be a JSON object.');
      }
      fields = parsed as Record<string, unknown>;
    }

    return { resource, action, recordId, fields };
  }
}
