import { ChangeDetectorRef, Component, OnInit } from '@angular/core';
import { AuthService, Facility } from '../../core/services/auth.service';
import { Router } from '@angular/router';

@Component({
  selector: 'app-facility-selection',
  standalone: false,
  templateUrl: './facility-selection-page.component.html',
  styleUrls: ['./facility-selection-page.component.css']
})
export class FacilitySelectionPageComponent implements OnInit {
  facilities: Facility[] = [];
  loading = true;
  error = '';
  selectingFacilityId: number | null = null;

  constructor(
    private authService: AuthService,
    private router: Router,
    private readonly changeDetector: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.loadFacilities();
  }

  signOut(): void {
    this.authService.logout();
  }

  loadFacilities(): void {
    this.loading = true;
    this.error = '';
    this.facilities = [];

    const portalId = Number(localStorage.getItem('portalId'));
    if (portalId < 1) {
      this.error = 'Select a portal before choosing a facility.';
      this.loading = false;
      return;
    }

    this.authService.getFacilities(portalId).subscribe({
      next: (facilities) => {
        this.facilities = facilities;
        this.loading = false;
        this.changeDetector.detectChanges();
      },
      error: () => {
        this.error = 'We could not load facilities. Check your connection and try again.';
        this.loading = false;
        this.changeDetector.detectChanges();
      }
    });
  }

  selectFacility(facility: Facility): void {
    const portalId = Number(localStorage.getItem('portalId'));
    this.error = '';
    this.selectingFacilityId = facility.facilityId;

    this.authService.selectFacility(portalId, facility.facilityId).subscribe({
      next: () => this.router.navigate(['/dashboard']),
      error: () => {
        this.selectingFacilityId = null;
        this.error = 'You do not have access to this facility. Choose another or contact your administrator.';
        this.changeDetector.detectChanges();
      }
    });
  }
}