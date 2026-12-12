import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

interface NavigationLink {
  label: string;
  routePath: string;
  resource: string;
  portalScoped: boolean;
  glyph: string;
}

interface NavigationGroup {
  label: string;
  links: NavigationLink[];
}

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="app-shell" [class.mobile-menu-open]="menuOpen">
      <aside class="app-sidebar">
        <a class="app-brand" routerLink="/dashboard" aria-label="Hospital Management home">
          <span class="brand-mark" aria-hidden="true">+</span>
          <span class="brand-copy">
            <strong>Hospital Management</strong>
            <small>CARE OPERATIONS</small>
          </span>
        </a>

        <div class="workspace-label">YOUR WORKSPACE</div>

        <nav class="sidebar-navigation" aria-label="Main navigation">
          <section class="navigation-group" *ngFor="let group of groups">
            <h2>{{ group.label }}</h2>
            <a
              *ngFor="let link of group.links"
              [routerLink]="link.routePath"
              routerLinkActive="active"
              [routerLinkActiveOptions]="{ exact: true }"
              (click)="closeMenu()">
              <span class="navigation-glyph" aria-hidden="true">{{ link.glyph }}</span>
              <span>{{ link.label }}</span>
            </a>
          </section>
          <p class="no-navigation" *ngIf="groups.length === 0">
            No sections are available for this account.
          </p>
        </nav>

        <div class="sidebar-footer">
          <span class="online-indicator"></span>
          <span>Secure workspace</span>
          <button type="button" class="sidebar-signout" (click)="logout()">Sign out</button>
        </div>
      </aside>

      <button
        *ngIf="menuOpen"
        class="sidebar-backdrop"
        type="button"
        aria-label="Close navigation"
        (click)="closeMenu()"></button>

      <div class="app-main">
        <header class="topbar">
          <div class="topbar-start">
            <button class="menu-toggle" type="button" aria-label="Toggle navigation" (click)="toggleMenu()">
              <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
                <path d="M4 6h16M4 12h16M4 18h16"></path>
              </svg>
            </button>
            <div class="breadcrumb">
              <span>Workspace</span>
              <span class="breadcrumb-divider">/</span>
              <strong>{{ currentPageTitle }}</strong>
            </div>
          </div>

          <div class="topbar-actions">
            <div class="facility-pill" *ngIf="facilityId">
              <span class="facility-dot"></span>
              <span>Facility {{ facilityId }}</span>
            </div>
            <div class="user-summary">
              <span class="user-avatar">{{ userInitials }}</span>
              <span class="user-copy">
                <strong>{{ displayName }}</strong>
                <small>Signed in</small>
              </span>
            </div>
            <button class="topbar-signout" type="button" (click)="logout()">Sign out</button>
          </div>
        </header>

        <main class="page-content">
          <router-outlet></router-outlet>
        </main>

        <footer class="app-footer">
          <span>Hospital Management System</span>
          <span>Secure care operations</span>
        </footer>
      </div>
    </div>
  `,
  styles: [`
    :host { display: block; min-height: 100vh; }

    .app-shell {
      min-height: 100vh;
      color: #1d2b41;
      background: #f4f7fb;
    }

    .app-sidebar {
      position: fixed;
      z-index: 20;
      inset: 0 auto 0 0;
      display: flex;
      width: 264px;
      flex-direction: column;
      overflow: hidden;
      color: #d3deeb;
      background: #11263c;
    }

    .app-brand {
      display: flex;
      min-height: 78px;
      align-items: center;
      gap: 12px;
      padding: 0 22px;
      border-bottom: 1px solid rgba(255, 255, 255, 0.08);
      color: #fff;
      text-decoration: none;
    }

    .brand-mark {
      display: grid;
      width: 38px;
      height: 38px;
      flex: 0 0 auto;
      place-items: center;
      border-radius: 12px;
      color: #fff;
      background: #1594a3;
      font-size: 28px;
      font-weight: 500;
      line-height: 1;
    }

    .brand-copy { display: flex; min-width: 0; flex-direction: column; gap: 4px; }
    .brand-copy strong { overflow: hidden; font-size: 13px; font-weight: 700; text-overflow: ellipsis; white-space: nowrap; }
    .brand-copy small { color: #7e9ab4; font-size: 9px; font-weight: 750; letter-spacing: 1.5px; }

    .workspace-label {
      padding: 25px 22px 12px;
      color: #718aa5;
      font-size: 9px;
      font-weight: 750;
      letter-spacing: 1.5px;
    }

    .sidebar-navigation {
      flex: 1;
      overflow-y: auto;
      padding: 0 12px 20px;
      scrollbar-color: #30455d transparent;
      scrollbar-width: thin;
    }

    .navigation-group { margin: 0 0 19px; }
    .navigation-group h2 {
      margin: 0;
      padding: 10px 10px 8px;
      color: #7c93ab;
      font-size: 9px;
      font-weight: 750;
      letter-spacing: 1.3px;
      text-transform: uppercase;
    }

    .navigation-group a {
      display: flex;
      min-height: 40px;
      align-items: center;
      gap: 11px;
      margin: 2px 0;
      padding: 0 10px;
      border-radius: 8px;
      color: #b7c7d8;
      font-size: 12px;
      font-weight: 550;
      text-decoration: none;
      transition: color 140ms ease, background 140ms ease;
    }

    .navigation-group a:hover { color: #fff; background: rgba(255, 255, 255, 0.07); }
    .navigation-group a.active { color: #fff; background: #1c425d; box-shadow: inset 3px 0 #46c0c5; }

    .navigation-glyph {
      display: grid;
      width: 25px;
      height: 25px;
      flex: 0 0 auto;
      place-items: center;
      border: 1px solid rgba(173, 202, 224, 0.2);
      border-radius: 7px;
      color: #8eb3c9;
      font-size: 9px;
      font-weight: 750;
    }

    .navigation-group a.active .navigation-glyph {
      border-color: rgba(70, 192, 197, 0.34);
      color: #67d9d4;
      background: rgba(70, 192, 197, 0.08);
    }

    .no-navigation { padding: 10px; color: #9db0c3; font-size: 12px; line-height: 1.6; }

    .sidebar-footer {
      display: flex;
      min-height: 62px;
      align-items: center;
      gap: 8px;
      padding: 0 18px;
      border-top: 1px solid rgba(255, 255, 255, 0.08);
      color: #91a7bc;
      font-size: 10px;
    }

    .online-indicator, .facility-dot {
      width: 7px;
      height: 7px;
      flex: 0 0 auto;
      border-radius: 50%;
      background: #4bc5a4;
      box-shadow: 0 0 0 3px rgba(75, 197, 164, 0.12);
    }

    .sidebar-signout {
      margin-left: auto;
      padding: 7px 9px;
      border: 1px solid rgba(255, 255, 255, 0.12);
      border-radius: 7px;
      color: #c2d0df;
      background: transparent;
      font-size: 10px;
    }

    .sidebar-signout:hover { color: #fff; background: rgba(255, 255, 255, 0.08); }

    .app-main {
      display: flex;
      min-height: 100vh;
      flex-direction: column;
      margin-left: 264px;
    }

    .topbar {
      position: sticky;
      z-index: 10;
      top: 0;
      display: flex;
      min-height: 72px;
      align-items: center;
      justify-content: space-between;
      gap: 20px;
      padding: 0 30px;
      border-bottom: 1px solid #e6ebf2;
      background: rgba(255, 255, 255, 0.96);
      backdrop-filter: blur(12px);
    }

    .topbar-start, .topbar-actions, .user-summary, .breadcrumb { display: flex; align-items: center; }
    .topbar-start { min-width: 0; gap: 15px; }
    .breadcrumb { gap: 10px; color: #8a97a9; font-size: 12px; white-space: nowrap; }
    .breadcrumb strong { overflow: hidden; color: #26364d; font-weight: 700; text-overflow: ellipsis; }
    .breadcrumb-divider { color: #c2cbd6; }

    .menu-toggle {
      display: grid;
      width: 36px;
      height: 36px;
      flex: 0 0 auto;
      place-items: center;
      border: 1px solid #e4e9f0;
      border-radius: 9px;
      color: #526179;
      background: #fff;
    }

    .menu-toggle:hover { color: #117d8a; border-color: #bfdfe1; }
    .menu-toggle svg { width: 18px; height: 18px; stroke: currentColor; stroke-linecap: round; stroke-width: 1.8; }
    .topbar-actions { gap: 19px; }

    .facility-pill {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 8px 11px;
      border: 1px solid #e5ebf1;
      border-radius: 20px;
      color: #56657a;
      background: #fafbfd;
      font-size: 10px;
      font-weight: 650;
      white-space: nowrap;
    }

    .facility-pill .facility-dot { width: 6px; height: 6px; }
    .user-summary { gap: 9px; }
    .user-avatar {
      display: grid;
      width: 35px;
      height: 35px;
      flex: 0 0 auto;
      place-items: center;
      border-radius: 50%;
      color: #117d8a;
      background: #e4f4f3;
      font-size: 11px;
      font-weight: 750;
    }

    .user-copy { display: flex; max-width: 180px; flex-direction: column; gap: 3px; }
    .user-copy strong { overflow: hidden; color: #26364d; font-size: 11px; text-overflow: ellipsis; white-space: nowrap; }
    .user-copy small { color: #8b97a8; font-size: 9px; }

    .topbar-signout {
      padding: 8px 11px;
      border: 1px solid #e1e7ef;
      border-radius: 8px;
      color: #607087;
      background: #fff;
      font-size: 10px;
      font-weight: 650;
    }

    .topbar-signout:hover { color: #9a3e45; border-color: #ebc8ca; background: #fffafa; }

    .page-content {
      width: 100%;
      max-width: 1600px;
      flex: 1;
      margin: 0 auto;
      padding: clamp(22px, 3vw, 38px);
    }

    .app-footer {
      display: flex;
      justify-content: space-between;
      gap: 16px;
      padding: 15px 30px;
      border-top: 1px solid #e8edf3;
      color: #96a1b0;
      background: #fff;
      font-size: 10px;
    }

    .sidebar-backdrop { display: none; }

    @media (max-width: 900px) {
      .app-sidebar { transform: translateX(-100%); transition: transform 180ms ease; }
      .mobile-menu-open .app-sidebar { transform: translateX(0); }
      .app-main { margin-left: 0; }
      .sidebar-backdrop {
        position: fixed;
        z-index: 15;
        inset: 0;
        display: block;
        border: 0;
        background: rgba(13, 30, 48, 0.42);
      }
      .topbar { min-height: 64px; padding: 0 18px; }
      .page-content { padding: 22px 18px; }
      .app-footer { padding-right: 18px; padding-left: 18px; }
    }

    @media (max-width: 560px) {
      .topbar-actions { gap: 10px; }
      .facility-pill { display: none; }
      .user-copy, .topbar-signout { display: none; }
      .topbar { gap: 10px; }
      .breadcrumb { max-width: 150px; font-size: 11px; }
      .app-footer { font-size: 9px; }
    }

    @media (prefers-reduced-motion: reduce) {
      *, *::before, *::after { transition-duration: 0.01ms !important; }
    }
  `]
})
export class MainLayoutComponent implements OnInit {
  currentUser: Record<string, unknown> = {};
  facilityId = localStorage.getItem('facilityId');
  menuOpen = false;
  groups: NavigationGroup[] = [];

  private readonly navigation: NavigationGroup[] = [
    {
      label: 'Overview',
      links: [
        { label: 'Dashboard', routePath: '/dashboard', resource: 'dashboard', portalScoped: true, glyph: 'DB' },
        { label: 'AI Copilot', routePath: '/ai-assistant', resource: 'dashboard', portalScoped: true, glyph: 'AI' }
      ]
    },
    {
      label: 'Clinical operations',
      links: [
        { label: 'Patients', routePath: '/patients', resource: 'patients', portalScoped: true, glyph: 'PT' },
        { label: 'Appointments', routePath: '/appointments', resource: 'appointments', portalScoped: true, glyph: 'AP' },
        { label: 'Providers', routePath: '/providers', resource: 'providers', portalScoped: true, glyph: 'PR' },
        { label: 'Medications', routePath: '/medications', resource: 'medications', portalScoped: true, glyph: 'RX' },
        { label: 'Pharmacy Queue', routePath: '/pharmacy', resource: 'pharmacy', portalScoped: true, glyph: 'PH' },
        { label: 'Encounters', routePath: '/encounters', resource: 'encounters', portalScoped: true, glyph: 'EN' },
        { label: 'Laboratory', routePath: '/labs', resource: 'labs', portalScoped: true, glyph: 'LB' },
        { label: 'Lab Request Queue', routePath: '/labqueue', resource: 'labqueue', portalScoped: true, glyph: 'LQ' },
        { label: 'Billing', routePath: '/bills', resource: 'bills', portalScoped: true, glyph: 'BL' }
      ]
    },
    {
      label: 'Administration',
      links: [
        { label: 'Users', routePath: '/users', resource: 'users', portalScoped: true, glyph: 'US' },
        { label: 'Facilities', routePath: '/facilities', resource: 'facilities', portalScoped: true, glyph: 'FA' },
        { label: 'Portals', routePath: '/portals', resource: 'portals', portalScoped: true, glyph: 'PO' },
        { label: 'Specialties', routePath: '/specialties', resource: 'specialties', portalScoped: true, glyph: 'SP' },
        { label: 'User Facilities', routePath: '/userfacilities', resource: 'userfacilities', portalScoped: true, glyph: 'UF' },
        { label: 'User Specialties', routePath: '/userspecialties', resource: 'userspecialties', portalScoped: true, glyph: 'US' },
        { label: 'Roles', routePath: '/roles', resource: 'roles', portalScoped: true, glyph: 'RO' },
        { label: 'User Roles', routePath: '/userroles', resource: 'userroles', portalScoped: true, glyph: 'UR' },
        { label: 'Patient Accounts', routePath: '/patientaccounts', resource: 'patientaccounts', portalScoped: true, glyph: 'PA' },
        { label: 'Authorization', routePath: '/authorization', resource: 'authorization', portalScoped: true, glyph: 'AU' },
        { label: 'Sessions', routePath: '/sessions', resource: 'sessions', portalScoped: true, glyph: 'SE' },
        { label: 'Login Tracking', routePath: '/userlogintracking', resource: 'userlogintracking', portalScoped: true, glyph: 'LT' },
        { label: 'Authentication', routePath: '/authentication', resource: 'authentication', portalScoped: true, glyph: 'AT' }
      ]
    }
  ];

  constructor(
    private readonly authService: AuthService,
    private readonly router: Router
  ) {}

  ngOnInit(): void {
    this.currentUser = this.authService.getCurrentUser() as Record<string, unknown>;
    const portalId = Number(localStorage.getItem('portalId'));
    this.groups = this.navigation
      .map(group => ({
        ...group,
        links: group.links.filter(link =>
          this.authService.hasPermission(
            link.resource,
            'view',
            link.portalScoped ? portalId : undefined
          ))
      }))
      .filter(group => group.links.length > 0);
  }

  get displayName(): string {
    const name = [this.currentUser['firstName'], this.currentUser['lastName']]
      .filter((value): value is string => typeof value === 'string' && value.length > 0)
      .join(' ');
    return name || String(this.currentUser['username'] ?? 'User');
  }

  get userInitials(): string {
    const initials = [this.currentUser['firstName'], this.currentUser['lastName']]
      .filter((value): value is string => typeof value === 'string' && value.length > 0)
      .map(value => value[0].toUpperCase())
      .join('');
    return initials || this.displayName.slice(0, 2).toUpperCase();
  }

  get currentPageTitle(): string {
    const routePath = this.router.url.split('?')[0];
    return this.navigation.flatMap(group => group.links)
      .find(link => link.routePath === routePath)?.label ?? 'Workspace';
  }

  toggleMenu(): void {
    this.menuOpen = !this.menuOpen;
  }

  closeMenu(): void {
    this.menuOpen = false;
  }

  logout(): void {
    this.authService.logout();
  }
}
