import { Routes, UrlMatcher, UrlSegment } from '@angular/router';

/**
 * Matches `coach` (new chat) and `coach/:conversationId` with ONE route config, so Angular reuses
 * the page between them. Two configs would destroy it when the first send moves the URL from
 * `/coach` to `/coach/:id` — and stop the reply that just started streaming.
 */
const coachMatcher: UrlMatcher = (segments) => {
  if (segments[0]?.path !== 'coach' || segments.length > 2) {
    return null;
  }

  const posParams: Record<string, UrlSegment> = {};
  if (segments[1]) {
    posParams['conversationId'] = segments[1];
  }
  return { consumed: segments, posParams };
};

export const aiCoachRoutes: Routes = [
  {
    title: 'Dailu - Coach',
    matcher: coachMatcher,
    loadComponent: () => import('./pages/coach-page/coach-page').then((m) => m.CoachPage),
  },
  {
    title: 'Dailu - Insights',
    path: 'insights',
    loadComponent: () => import('./pages/insights-page/insights-page').then((m) => m.InsightsPage),
  },
];
