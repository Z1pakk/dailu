import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Store } from '@ngxs/store';
import { UserProfileGetProfile } from '@user-profile/state/user-profile.action';
import { HabitGetHabits } from '@habits/state/habit.action';
import { HabitEntryGetHabitEntries } from '@habit-entries/state/habit-entry.action';
import { RouterLink, RouterOutlet } from '@angular/router';
import { MainSidebar } from '@layout/main-layout/main-sidebar/main-sidebar';
import { MainMobileBar } from '@layout/main-layout/main-mobile-bar/main-mobile-bar';
import { MainTabbar } from '@layout/main-layout/main-tabbar/main-tabbar';
import { CoachOverlayService } from '@ai-coach/state/coach-overlay.service';
import { CoachOverlay } from '@ai-coach/ui/coach-overlay/coach-overlay';

/** Desktop: sidebar + content. Below lg: top bar + content + bottom tab bar. */
@Component({
  selector: 'app-main-layout',
  imports: [RouterOutlet, RouterLink, MainSidebar, MainMobileBar, MainTabbar, CoachOverlay],
  templateUrl: './main-layout.html',
  styleUrl: './main-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainLayout {
  protected readonly year = new Date().getFullYear();
  protected readonly coachOverlay = inject(CoachOverlayService);

  constructor() {
    // The sidebar and mobile bar show the user's name and initials; the streak chips in the
    // page headers and the mobile bar read habits and entries, loaded once here.
    inject(Store).dispatch([new UserProfileGetProfile(), new HabitGetHabits(), new HabitEntryGetHabitEntries()]);
  }
}
