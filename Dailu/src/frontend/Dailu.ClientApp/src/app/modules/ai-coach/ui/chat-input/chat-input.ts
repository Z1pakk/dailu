import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Tooltip } from 'primeng/tooltip';
import { PromptChips } from '@ai-coach/ui/prompt-chips/prompt-chips';

/** Same limit as ConversationAggregate.MessageMaxLength. */
export const MESSAGE_MAX_LENGTH = 2000;

/**
 * Starter questions (Figma "Prompt chip"). A click sends the label as is. Each one is answerable
 * with the coach's tools: habit stats (week, slipping habit) and the note search (obstacles).
 */
const PROMPTS = ['How was last week?', 'Which habit slips most?', 'What holds me back?'] as const;

/** Composer (Figma `123:7179`): prompt chips, input, mic (phase 3), send / stop. */
@Component({
  selector: 'app-chat-input',
  imports: [Button, InputText, Tooltip, PromptChips],
  templateUrl: './chat-input.html',
  styleUrl: './chat-input.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChatInput {
  public readonly $busy = input(false, { alias: 'busy' });

  public readonly send = output<string>();
  public readonly stop = output<void>();

  protected readonly prompts = PROMPTS;
  protected readonly maxLength = MESSAGE_MAX_LENGTH;
  protected readonly $text = signal('');
  protected readonly $canSend = computed(() => !this.$busy() && this.$text().trim().length > 0);

  protected onInput(event: Event): void {
    this.$text.set((event.target as HTMLInputElement).value);
  }

  protected submit(): void {
    if (!this.$canSend()) {
      return;
    }
    this.send.emit(this.$text().trim());
    this.$text.set('');
  }

  protected sendPrompt(prompt: string): void {
    if (!this.$busy()) {
      this.send.emit(prompt);
    }
  }
}
