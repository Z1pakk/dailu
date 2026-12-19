import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';

/** Floating AI coach button (Figma `120:5645`): opens a new coach chat. */
@Component({
  selector: 'app-coach-button',
  imports: [RouterLink, ButtonDirective, Tooltip],
  template: `
    <a pButton routerLink="/app/coach" icon="pi pi-sparkles" [rounded]="true" aria-label="Ask the AI coach"
       pTooltip="Ask the coach" tooltipPosition="left" [dt]="tokens"></a>
  `,
  styleUrl: './coach-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoachButton {
  protected readonly tokens = { root: { iconOnlyWidth: '56px' } };
}
