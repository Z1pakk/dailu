import { Injectable, signal } from '@angular/core';

/** Whether the floating coach chat is open. The floating button toggles it; the main layout shows it. */
@Injectable({
  providedIn: 'root',
})
export class CoachOverlayService {
  private readonly _open = signal(false);

  public readonly $open = this._open.asReadonly();

  public open(): void {
    this._open.set(true);
  }

  public close(): void {
    this._open.set(false);
  }

  public toggle(): void {
    this._open.update((open) => !open);
  }
}
