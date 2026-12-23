import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Suggested questions for the coach (Figma "Prompt chip" `117:5802`). The parent lays them out. */
@Component({
  selector: 'app-prompt-chips',
  template: `
    @for (prompt of prompts(); track prompt) {
      <button type="button" class="chip dl-label" [disabled]="disabled()" (click)="picked.emit(prompt)">
        <i class="pi pi-sparkles" aria-hidden="true"></i>
        {{ prompt }}
      </button>
    }
  `,
  styleUrl: './prompt-chips.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'group',
    'aria-label': 'Suggested questions',
  },
})
export class PromptChips {
  readonly prompts = input.required<readonly string[]>();
  readonly disabled = input(false);

  readonly picked = output<string>();
}
