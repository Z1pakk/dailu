import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { Tooltip } from 'primeng/tooltip';
import { CoachOverlayService } from '@ai-coach/state/coach-overlay.service';

/** Floating AI coach button (Figma `120:5645`): opens and closes the floating coach chat. */
@Component({
  selector: 'app-coach-button',
  imports: [ButtonDirective, Tooltip],
  template: `
    <button pButton type="button" [icon]="overlay.$open() ? 'pi pi-times' : 'pi pi-sparkles'" [rounded]="true"
            [attr.aria-label]="overlay.$open() ? 'Close the coach' : 'Ask the AI coach'"
            [attr.aria-expanded]="overlay.$open()"
            pTooltip="Ask the coach" tooltipPosition="left" [tooltipDisabled]="overlay.$open()"
            [dt]="tokens" (click)="overlay.toggle()"></button>
  `,
  styleUrl: './coach-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoachButton {
  protected readonly overlay = inject(CoachOverlayService);
  protected readonly tokens = { root: { iconOnlyWidth: '56px' } };
}
