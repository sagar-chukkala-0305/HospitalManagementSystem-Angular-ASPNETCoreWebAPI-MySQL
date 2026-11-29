import { Injectable } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivate, CanActivateChild, Router, UrlTree } from '@angular/router';
import { AuthService } from './services/auth.service';

@Injectable({ providedIn: 'root' })
export class AuthGuard implements CanActivate, CanActivateChild {
  constructor(private authService: AuthService, private router: Router) {}

  canActivate(route: ActivatedRouteSnapshot): boolean | UrlTree {
    return this.checkAccess(route);
  }

  canActivateChild(route: ActivatedRouteSnapshot): boolean | UrlTree {
    return this.checkAccess(route);
  }

  private checkAccess(route: ActivatedRouteSnapshot): boolean | UrlTree {
    if (!this.authService.isAuthenticated()) {
      return this.router.parseUrl('/login');
    }

    const routeData = route.pathFromRoot.reduce(
      (data, current) => ({ ...data, ...current.data }),
      {} as Record<string, unknown>
    );

    if (routeData['requiresPortal'] && !localStorage.getItem('portalId')) {
      return this.router.parseUrl('/portal-selection');
    }

    if (routeData['requiresFacility'] && !localStorage.getItem('facilityId')) {
      return this.router.parseUrl('/facility-selection');
    }

    return true;
  }
}
