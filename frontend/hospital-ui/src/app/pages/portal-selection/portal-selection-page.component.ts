import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';
import { Router } from '@angular/router';

@Component({
  selector: 'app-portal-selection',
  standalone: false,
  templateUrl: './portal-selection-page.component.html'
})
export class PortalSelectionPageComponent implements OnInit {
  portals: any[] = [];
  loading = true;
  error = '';

  constructor(
    private authService: AuthService,
    private router: Router,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadPortals();
  }

  loadPortals(): void {
    this.authService.getPortals().subscribe({
      next: (portals) => {
        this.portals = portals;
        this.loading = false;
        if (portals.length === 0) this.error = 'Your account has no active portal assignments.';
        this.changeDetector.detectChanges();
      },
      error: () => {
        this.error = 'Failed to load portals. Please sign in again.';
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  selectPortal(portal: any): void {
    this.authService.selectPortal(portal.portalId);
    this.router.navigate(['/facility-selection']);
  }
}