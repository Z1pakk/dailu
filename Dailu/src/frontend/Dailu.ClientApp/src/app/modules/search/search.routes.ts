import { Routes } from '@angular/router';

/** Not in the sidebar: reached from the top-bar search popover ("Show all results"). */
export const searchRoutes: Routes = [
  {
    title: 'Dailu - Search',
    path: 'search',
    loadComponent: () => import('./pages/search-page/search-page').then((m) => m.SearchPage),
  },
];
