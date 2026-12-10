import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Button } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { StreakChip } from '@habits/ui/streak-chip/streak-chip';
import { GlobalSearch } from '@search/ui/global-search/global-search';

/**
 * Header of every app page: heading, global search, streak chip, notifications.
 * Pages project the rest: `<span subtitle>` under the heading, `<p-button actions>` on the right.
 * Below lg the mobile bar has the search, chip and bell, so only the heading (and opted-in actions) stay.
 */
@Component({
  selector: 'app-page-header',
  imports: [Button, Tooltip, StreakChip, GlobalSearch],
  templateUrl: './page-header.html',
  styleUrl: './page-header.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageHeader {
  public readonly $heading = input.required<string>({ alias: 'heading' });
  /** Off on the search page, which has its own search box. */
  public readonly $showSearch = input(true, { alias: 'showSearch' });
  /** Keep the projected actions below lg, for pages with no other way to reach them (e.g. Save). */
  public readonly $mobileActions = input(false, { alias: 'mobileActions' });
}
