import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * "Checking your entries…" line shown while the coach calls a tool (Figma "Tool status"
 * `117:5787`). It explains the pause before text appears.
 */
@Component({
  selector: 'app-tool-status',
  template: `
    <img class="spinner" src="assets/images/ai-coach/tool-spinner.svg" width="14" height="14" alt="" />
    <span class="dl-mono-sm">{{ $label() }}</span>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      color: var(--p-text-muted-color);
    }

    .spinner {
      flex-shrink: 0;
    }

    @media (prefers-reduced-motion: no-preference) {
      .spinner {
        animation: tool-spin 900ms linear infinite;
      }
    }

    @keyframes tool-spin {
      to {
        transform: rotate(360deg);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'status' },
})
export class ToolStatus {
  public readonly $label = input.required<string>({ alias: 'label' });
}
