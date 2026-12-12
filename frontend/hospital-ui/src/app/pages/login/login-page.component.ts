import { ChangeDetectorRef, Component, OnDestroy } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

type VoiceField = 'username' | 'password';

interface SpeechRecognitionAlternativeLike {
  transcript: string;
}

interface SpeechRecognitionResultLike extends ArrayLike<SpeechRecognitionAlternativeLike> {
  isFinal: boolean;
}

interface SpeechRecognitionEventLike extends Event {
  results: ArrayLike<SpeechRecognitionResultLike>;
}

interface SpeechRecognitionLike {
  lang: string;
  interimResults: boolean;
  maxAlternatives: number;
  onresult: ((event: SpeechRecognitionEventLike) => void) | null;
  onerror: ((event: Event & { error?: string }) => void) | null;
  onend: (() => void) | null;
  start(): void;
  stop(): void;
}

interface SpeechRecognitionConstructor {
  new(): SpeechRecognitionLike;
}

@Component({
  selector: 'app-login-page',
  standalone: false,
  templateUrl: './login-page.component.html',
  styleUrls: ['./login-page.component.css']
})
export class LoginPageComponent implements OnDestroy {
  loginForm: FormGroup;
  readonly currentYear = new Date().getFullYear();
  loading = false;
  error = '';
  rememberMe = false;
  voiceDialogOpen = false;
  voiceField: VoiceField = 'username';
  voiceTranscript = '';
  voiceListening = false;
  voiceMessage = '';
  voiceError = '';
  private recognition: SpeechRecognitionLike | null = null;

  get speechRecognitionSupported(): boolean {
    const speechWindow = window as Window & {
      SpeechRecognition?: SpeechRecognitionConstructor;
      webkitSpeechRecognition?: SpeechRecognitionConstructor;
    };
    return !!(speechWindow.SpeechRecognition || speechWindow.webkitSpeechRecognition);
  }

  constructor(
    private fb: FormBuilder,
    private authService: AuthService,
    private router: Router,
    private readonly changeDetector: ChangeDetectorRef
  ) {
    this.loginForm = this.fb.group({
      username: ['', Validators.required],
      password: ['', Validators.required],
      rememberMe: [false]
    });
  }

  openVoiceDialog(field: VoiceField): void {
    this.stopVoiceInput();
    this.voiceField = field;
    this.voiceTranscript = this.loginForm.get(field)?.value ?? '';
    this.voiceMessage = '';
    this.voiceError = '';
    this.voiceDialogOpen = true;
  }

  startVoiceInput(): void {
    const speechWindow = window as Window & {
      SpeechRecognition?: SpeechRecognitionConstructor;
      webkitSpeechRecognition?: SpeechRecognitionConstructor;
    };
    const Recognition = speechWindow.SpeechRecognition || speechWindow.webkitSpeechRecognition;

    if (!Recognition) {
      this.voiceError = 'Voice input is not supported by this browser. Please type your details.';
      return;
    }

    this.stopVoiceInput();
    this.voiceError = '';
    this.voiceTranscript = '';
    this.voiceMessage = `Listening for your ${this.voiceField}.`;

    const recognition = new Recognition();
    this.recognition = recognition;
    recognition.lang = 'en-US';
    recognition.interimResults = false;
    recognition.maxAlternatives = 1;
    this.voiceListening = true;

    recognition.onresult = (event) => {
      const transcript = event.results[0]?.[0]?.transcript.trim() ?? '';
      if (!transcript) {
        this.voiceError = 'No speech was recognized. Please try again.';
        return;
      }

      this.voiceTranscript = transcript;
      this.voiceMessage = `${this.voiceField === 'username' ? 'Username' : 'Password'} recognized. Review it, then use it to fill the form.`;
      this.changeDetector.detectChanges();
    };

    recognition.onerror = (event) => {
      this.voiceError = event.error === 'not-allowed'
        ? 'Microphone access was denied. Allow microphone access or type your details.'
        : event.error === 'no-speech'
          ? 'No speech was detected. Please try again.'
          : event.error === 'audio-capture'
            ? 'No microphone was found. Connect a microphone or type your details.'
            : 'Voice input failed. Please try again or type your details.';
      this.voiceListening = false;
      this.changeDetector.detectChanges();
    };

    recognition.onend = () => {
      if (this.recognition === recognition) {
        this.recognition = null;
        this.voiceListening = false;
        this.changeDetector.detectChanges();
      }
    };

    try {
      recognition.start();
    } catch {
      this.recognition = null;
      this.voiceListening = false;
      this.voiceError = 'Could not start voice input. Please try again or type your details.';
    }
  }

  stopVoiceInput(): void {
    if (this.recognition) {
      this.recognition.stop();
      this.recognition = null;
    }
    this.voiceListening = false;
  }

  applyVoiceInput(): void {
    const transcript = this.voiceTranscript.trim();
    if (!transcript) {
      this.voiceError = `Speak your ${this.voiceField} before filling the form.`;
      return;
    }

    const control = this.loginForm.get(this.voiceField);
    control?.setValue(transcript);
    control?.markAsTouched();
    control?.markAsDirty();
    this.closeVoiceDialog();
  }

  closeVoiceDialog(): void {
    this.stopVoiceInput();
    this.voiceDialogOpen = false;
  }

  ngOnDestroy(): void {
    this.stopVoiceInput();
  }

  onSubmit(): void {
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }

    this.loading = true;
    this.error = '';

    const { username, password, rememberMe } = this.loginForm.value;

    this.authService.login({ username, password, rememberMe }).subscribe({
      next: (response) => {
        this.loading = false;
        if (response.portals?.length === 1) {
          this.authService.selectPortal(response.portals[0].portalId);
          this.router.navigate(['/facility-selection']);
        } else if (response.portals?.length > 1) {
          this.router.navigate(['/portal-selection']);
        } else {
          this.error = 'Your account is not assigned to an active portal.';
          this.changeDetector.detectChanges();
        }
      },
      error: (err) => {
        this.loading = false;
        this.error = err.error?.message || 'Login failed. Please try again.';
        this.changeDetector.detectChanges();
      }
    });
  }
}