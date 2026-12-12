import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { LoginPageComponent } from './pages/login/login-page.component';
import { PortalSelectionPageComponent } from './pages/portal-selection/portal-selection-page.component';
import { FacilitySelectionPageComponent } from './pages/facility-selection/facility-selection-page.component';
import { MainLayoutComponent } from './layouts/main-layout/main-layout.component';
import { DashboardComponent } from './pages/dashboard/dashboard.component';
import { PatientsComponent } from './pages/patients/patients.component';
import { AppointmentsComponent } from './pages/appointments/appointments.component';
import { EncountersComponent } from './pages/encounters/encounters.component';
import { ProvidersComponent } from './pages/providers/providers.component';
import { MedicationsComponent } from './pages/medications/medications.component';
import { LaboratoryComponent } from './pages/laboratory/laboratory.component';
import { BillingComponent } from './pages/billing/billing.component';
import { ResourcePageComponent } from './pages/resource-page/resource-page.component';
import { AdminResourcePageComponent } from './pages/resource-page/admin-resource-page.component';
import { WorkQueueComponent } from './pages/work-queue/work-queue.component';
import { AiAssistantComponent } from './pages/ai-assistant/ai-assistant.component';
import { AuthGuard } from './core/auth.guard';

const routes: Routes = [
  { path: '', redirectTo: '/login', pathMatch: 'full' },
  { path: 'login', component: LoginPageComponent },
  {
    path: 'portal-selection',
    component: PortalSelectionPageComponent,
    canActivate: [AuthGuard],
    data: { requiresAuthentication: true }
  },
  {
    path: 'facility-selection',
    component: FacilitySelectionPageComponent,
    canActivate: [AuthGuard],
    data: { requiresAuthentication: true, requiresPortal: true }
  },
  {
    path: '',
    component: MainLayoutComponent,
    canActivate: [AuthGuard],
    canActivateChild: [AuthGuard],
    data: { requiresAuthentication: true, requiresPortal: true, requiresFacility: true },
    children: [
      { path: 'dashboard', component: DashboardComponent },
      { path: 'ai-assistant', component: AiAssistantComponent },
      { path: 'patients', component: PatientsComponent },
      { path: 'appointments', component: AppointmentsComponent },
      { path: 'encounters', component: EncountersComponent },
      { path: 'providers', component: ProvidersComponent },
      { path: 'medications', component: MedicationsComponent },
      { path: 'labs', component: LaboratoryComponent },
      { path: 'bills', component: BillingComponent },
      {
        path: 'pharmacy',
        component: WorkQueueComponent,
        data: { queue: 'pharmacy' }
      },
      {
        path: 'labqueue',
        component: WorkQueueComponent,
        data: { queue: 'laboratory' }
      },
      {
        path: 'users',
        component: AdminResourcePageComponent,
        data: { title: 'Users', endpoint: 'central/users', resource: 'users' }
      },
      {
        path: 'facilities',
        component: AdminResourcePageComponent,
        data: { title: 'Facilities', endpoint: 'central/facilities', resource: 'facilities' }
      },
      {
        path: 'portals',
        component: AdminResourcePageComponent,
        data: { title: 'Portals', endpoint: 'central/portals', resource: 'portals' }
      },
      ...['userfacilities', 'specialties', 'userspecialties', 'roles', 'userroles', 'patientaccounts'].map(resource => ({
        path: resource,
        component: AdminResourcePageComponent,
        data: { title: titleFromResource(resource), endpoint: `central/${resource}`, resource }
      })),
      ...['sessions', 'userlogintracking', 'authentication'].map(resource => ({
          path: resource,
          component: ResourcePageComponent,
          data: { title: titleFromResource(resource), endpoint: `central/${resource}`, resource }
        })),
      {
        path: 'authorization',
        component: AdminResourcePageComponent,
        data: { title: 'Authorization', endpoint: 'central/authorization', resource: 'authorization' }
      }
    ]
  },
  { path: '**', redirectTo: '/login' }
];

function titleFromResource(resource: string): string {
  const labels: Record<string, string> = {
    userfacilities: 'User Facilities',
    userspecialties: 'User Specialties',
    userroles: 'User Roles',
    patientaccounts: 'Patient Accounts',
    userlogintracking: 'User Login Tracking'
  };
  if (labels[resource]) return labels[resource];

  return resource
    .replace(/[_-]/g, ' ')
    .replace(/^./, first => first.toUpperCase());
}

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }