import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { AuthService, Portal } from '../../core/services/auth.service';
import { Router } from '@angular/router';

@Component({
  selector: 'app-portal-selection',
  standalone: false,
  templateUrl: './portal-selection-page.component.html',
  styleUrls: ['./portal-selection-page.component.css']
})
export class PortalSelectionPageComponent implements OnInit {
  portals: Portal[] = [];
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
    this.loading = true;
    this.error = '';
    this.portals = [];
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

  selectPortal(portal: Portal): void {
    this.authService.selectPortal(portal.portalId, portal.portalName);
    this.router.navigate(['/facility-selection']);
  }

  signOut(): void {
    this.authService.logout();
  }
}