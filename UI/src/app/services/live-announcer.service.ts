import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class LiveAnnouncerService {
  private readonly messageSignal = signal('');

  readonly message = this.messageSignal.asReadonly();

  announce(message: string): void {
    this.messageSignal.set('');
    queueMicrotask(() => this.messageSignal.set(message));
  }
}
