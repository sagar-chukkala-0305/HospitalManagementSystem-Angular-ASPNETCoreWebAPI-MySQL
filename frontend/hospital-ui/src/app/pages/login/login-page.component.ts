import { ChangeDetectorRef, Component } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-login-page',
  standalone: false,
  templateUrl: './login-page.component.html',
  styleUrls: ['./login-page.component.css']
})
export class LoginPageComponent {
  loginForm: FormGroup;
  readonly currentYear = new Date().getFullYear();
  loading = false;
  error = '';
  rememberMe = false;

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