import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Store } from '@ngxs/store';
import { UserProfileGetProfile } from '@user-profile/state/user-profile.action';
import { HabitGetHabits } from '@habits/state/habit.action';
import { HabitEntryGetHabitEntries } from '@habit-entries/state/habit-entry.action';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { GlobalSearch } from '@search/ui/global-search/global-search';
import { MainSidebar } from '@layout/main-layout/main-sidebar/main-sidebar';
import { MainMobileBar } from '@layout/main-layout/main-mobile-bar/main-mobile-bar';
import { MainTabbar } from '@layout/main-layout/main-tabbar/main-tabbar';

/** Desktop: sidebar + search row + content. Below lg: top bar + content + bottom tab bar. */
@Component({
  selector: 'app-main-layout',
  imports: [RouterOutlet, RouterLink, GlobalSearch, MainSidebar, MainMobileBar, MainTabbar],
  templateUrl: './main-layout.html',
  styleUrl: './main-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainLayout {
  private readonly _router = inject(Router);

  protected readonly year = new Date().getFullYear();

  /** The search page has its own search box, so the global one is hidden there. */
  protected readonly $isSearchPage = toSignal(
    this._router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      startWith(null),
      map(() => this._router.url.startsWith('/app/search')),
    ),
    { initialValue: false },
  );

  constructor() {
    // The sidebar and mobile bar show the user's name and initials; the streak chips in the
    // page headers and the mobile bar read habits and entries, loaded once here.
    inject(Store).dispatch([new UserProfileGetProfile(), new HabitGetHabits(), new HabitEntryGetHabitEntries()]);
  }
}
