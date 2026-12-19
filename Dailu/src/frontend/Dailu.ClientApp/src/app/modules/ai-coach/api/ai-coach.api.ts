import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpDownloadProgressEvent, HttpEventType, HttpParams } from '@angular/common/http';
import { map, Observable } from 'rxjs';
import { environment } from '@environment';
import { httpContext } from '@shared/lib/api/context/http-request.context';
import { createSseParser } from '@ai-coach/lib/parse-sse';
import { CoachStreamEvent } from '@ai-coach/models/coach-stream-event.model';
import { ConversationModel } from '@ai-coach/models/conversation.model';
import { CreateConversationResponseModel } from '@ai-coach/models/responses/create-conversation.response';
import { GetConversationsResponseModel } from '@ai-coach/models/responses/get-conversations.response';
import { GetMessagesResponseModel } from '@ai-coach/models/responses/get-messages.response';

export const MESSAGES_PAGE_SIZE = 50;

@Injectable({
  providedIn: 'root',
})
export class AiCoachApi {
  private readonly _http = inject(HttpClient);

  private readonly baseUrl = `${environment.apiUrl}/ai-coach/conversations`;

  /** `GET /ai-coach/conversations` — the user's chats, newest first. */
  public getConversations(): Observable<ConversationModel[]> {
    return this._http.get<GetConversationsResponseModel>(this.baseUrl).pipe(map((r) => r.conversations));
  }

  /** `POST /ai-coach/conversations` — called on the first send; the first message is the title. */
  public createConversation(title: string): Observable<string> {
    return this._http.post<CreateConversationResponseModel>(this.baseUrl, { title }).pipe(map((r) => r.id));
  }

  /** `GET …/{id}/messages?before=&take=` — newest page without `before`, older pages with it. */
  public getMessages(conversationId: string, before: string | null = null): Observable<GetMessagesResponseModel> {
    let params = new HttpParams().set('take', MESSAGES_PAGE_SIZE);
    if (before) {
      params = params.set('before', before);
    }

    return this._http.get<GetMessagesResponseModel>(`${this.baseUrl}/${conversationId}/messages`, { params });
  }

  /** `DELETE /ai-coach/conversations/{id}` (soft delete). */
  public deleteConversation(conversationId: string): Observable<void> {
    return this._http.delete<void>(`${this.baseUrl}/${conversationId}`);
  }

  /**
   * `POST …/{id}/messages` — sends the message and streams the reply as SSE.
   * `EventSource` can't send the Authorization header or a body, so this goes through HttpClient
   * with progress events: the JWT interceptor and token refresh keep working.
   * Unsubscribing aborts the request, and the server stops generating.
   * Errors stay quiet here: the chat shows them in the bubble.
   */
  public streamMessage(conversationId: string, content: string): Observable<CoachStreamEvent> {
    return new Observable<CoachStreamEvent>((subscriber) => {
      let seen = 0;
      const parser = createSseParser<CoachStreamEvent>((event) => subscriber.next(event));

      const sub = this._http
        .post(
          `${this.baseUrl}/${conversationId}/messages`,
          { content },
          {
            observe: 'events',
            reportProgress: true,
            responseType: 'text',
            context: httpContext().showErrorNotification(false).build(),
          },
        )
        .subscribe({
          next: (e) => {
            if (e.type === HttpEventType.DownloadProgress) {
              const text = (e as HttpDownloadProgressEvent).partialText ?? '';
              parser.push(text.slice(seen)); // only the new part
              seen = text.length;
            } else if (e.type === HttpEventType.Response) {
              // The last bytes can arrive with the response itself, after the final progress event.
              const text = e.body ?? '';
              parser.push(text.slice(seen) + '\n\n');
              seen = text.length;
            }
          },
          error: (err) => subscriber.error(err),
          complete: () => subscriber.complete(),
        });

      return () => sub.unsubscribe();
    });
  }
}
