/**
 * Incremental Server-Sent Events parser. Feed it raw text as it arrives (`push`); it emits one
 * `{ type: <event name>, ...JSON data }` per complete event. Chunks may split anywhere — mid-line,
 * mid-JSON — so an unfinished block waits in the buffer for the next chunk.
 */
export interface SseParser {
  push(chunk: string): void;
}

export function createSseParser<T extends { type: string }>(onEvent: (event: T) => void): SseParser {
  let buffer = '';

  return {
    push(chunk: string): void {
      buffer += chunk.replace(/\r\n?/g, '\n');

      // Events are separated by a blank line; the last piece may be incomplete.
      let end = buffer.indexOf('\n\n');
      while (end !== -1) {
        const block = buffer.slice(0, end);
        buffer = buffer.slice(end + 2);

        const event = parseBlock<T>(block);
        if (event) {
          onEvent(event);
        }

        end = buffer.indexOf('\n\n');
      }
    },
  };
}

function parseBlock<T extends { type: string }>(block: string): T | null {
  let type = 'message'; // the SSE default when no `event:` line is sent
  const data: string[] = [];

  for (const line of block.split('\n')) {
    if (line === '' || line.startsWith(':')) {
      continue; // comment / keep-alive
    }

    const colon = line.indexOf(':');
    const field = colon === -1 ? line : line.slice(0, colon);
    // One optional space after the colon belongs to the syntax, not the value.
    const value = colon === -1 ? '' : line.slice(colon + 1).replace(/^ /, '');

    if (field === 'event') {
      type = value;
    } else if (field === 'data') {
      data.push(value);
    }
  }

  if (data.length === 0) {
    return null;
  }

  try {
    const payload: unknown = JSON.parse(data.join('\n'));
    if (payload === null || typeof payload !== 'object') {
      return null;
    }
    return { ...(payload as object), type } as T;
  } catch {
    return null; // malformed data: skip the event rather than break the stream
  }
}
