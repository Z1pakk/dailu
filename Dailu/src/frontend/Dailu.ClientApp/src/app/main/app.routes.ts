import { Routes } from '@angular/router';
import { authRoutes } from '@auth/auth.routes';
import { landingRoutes } from '../modules/landing/landing.routes';
import { authGuard } from '@auth/auth-guard';
import { habitRoutes } from '@habits/habit.routes';
import { notAuthGuard } from '@auth/not-auth.guard';
import { dashboardRoutes } from '@dashboard/dashboard.routes';
import { tagRoutes } from '@tags/tag.routes';
import { habitEntryRoutes } from '@habit-entries/habit-entry.routes';
import { userProfileRoutes } from '../modules/user-profile/user-profile.routes';
import { integrationRoutes } from '@integrations/integration.routes';
import { searchRoutes } from '@search/search.routes';
import { aiCoachRoutes } from '@ai-coach/ai-coach.routes';

export const routes: Routes = [
  {
    path: '',
    canActivate: [],
    loadComponent: () =>
      import('@layout/landing-layout/landing-layout').then(
        (m) => m.LandingLayout,
      ),
    children: [...landingRoutes],
  },
  {
    path: '',
    canActivate: [notAuthGuard],
    loadComponent: () =>
      import('@layout/auth-layout/auth-layout').then((m) => m.AuthLayout),
    children: [...authRoutes],
  },
  {
    path: 'app',
    canActivate: [authGuard],
    loadComponent: () =>
      import('@layout/main-layout/main-layout').then((m) => m.MainLayout),
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      ...dashboardRoutes,
      ...habitRoutes,
      ...tagRoutes,
      ...habitEntryRoutes,
      ...searchRoutes,
      ...aiCoachRoutes,
      // Before the profile routes: it owns the old `profile/integrations` redirects.
      ...integrationRoutes,
      ...userProfileRoutes,
    ],
  },

  // otherwise redirect to home
  { path: '**', redirectTo: '/' },
];
