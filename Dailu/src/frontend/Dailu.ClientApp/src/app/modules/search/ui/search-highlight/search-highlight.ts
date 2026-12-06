import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { HighlightSegment } from '@search/lib/search-hits';

/** Renders highlight segments; matched parts in <mark> (primary color, semibold). */
@Component({
  selector: 'app-search-highlight',
  template: `@for (s of $segments(); track $index) {@if (s.isMatch) {<mark>{{ s.text }}</mark>} @else {{{ s.text }}}}`,
  styles: `
    mark {
      background: none;
      color: var(--p-primary-color);
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchHighlight {
  public readonly $segments = input.required<HighlightSegment[]>({ alias: 'segments' });
}
