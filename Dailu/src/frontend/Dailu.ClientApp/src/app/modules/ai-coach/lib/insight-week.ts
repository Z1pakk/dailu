import { addDays } from 'date-fns/addDays';
import { format } from 'date-fns/format';
import { parseISO } from 'date-fns/parseISO';

/** "14 – 20 Dec 2026", "30 Nov – 6 Dec 2026", "28 Dec 2026 – 3 Jan 2027". */
export function weekLabel(weekStart: string): string {
  const start = parseISO(weekStart);
  const end = addDays(start, 6);

  let startFormat = 'd';
  if (start.getFullYear() !== end.getFullYear()) {
    startFormat = 'd MMM yyyy';
  } else if (start.getMonth() !== end.getMonth()) {
    startFormat = 'd MMM';
  }

  return `${format(start, startFormat)} – ${format(end, 'd MMM yyyy')}`;
}
