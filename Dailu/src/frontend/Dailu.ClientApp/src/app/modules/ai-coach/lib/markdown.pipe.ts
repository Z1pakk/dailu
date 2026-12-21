import { Pipe, PipeTransform } from '@angular/core';
import { Marked, Tokens } from 'marked';

const HTML_ESCAPES: Record<string, string> = {
  '&': '&amp;',
  '<': '&lt;',
  '>': '&gt;',
  '"': '&quot;',
  "'": '&#39;',
};

/** A leading "[2026-12-21] " date tag. */
const DATE_TAG = /^\s*\[\d{4}-\d{2}-\d{2}\]\s*/;

function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, (char) => HTML_ESCAPES[char] ?? char);
}

/**
 * The coach's Markdown as HTML. Raw HTML from the model is shown as text, not rendered.
 * Bind the result with `[innerHTML]`: Angular's sanitizer cleans it there.
 */
const markdown = new Marked({
  async: false,
  gfm: true,
  breaks: true,
  renderer: {
    html(token: Tokens.HTML | Tokens.Tag): string {
      return escapeHtml(token.text);
    },
  },
});

@Pipe({ name: 'markdown' })
export class MarkdownPipe implements PipeTransform {
  public transform(text: string | null | undefined): string {
    if (!text) {
      return '';
    }

    // Older replies were saved with the "[yyyy-MM-dd] " tag the model copied from its history.
    return markdown.parse(text.replace(DATE_TAG, '')) as string;
  }
}
