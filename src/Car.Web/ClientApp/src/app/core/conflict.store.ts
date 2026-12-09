import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ConflictStore {
  readonly message = signal<string | null>(null);
  private reloadLatest: (() => void) | null = null;

  report(): void {
    this.message.set('This CAR changed since you loaded it. Reload the latest data before continuing.');
  }

  registerReload(action: () => void): void {
    this.reloadLatest = action;
  }

  clearReload(action: () => void): void {
    if (this.reloadLatest === action) {
      this.reloadLatest = null;
    }
  }

  reload(): void {
    this.reloadLatest?.();
    this.message.set(null);
  }

  dismiss(): void {
    this.message.set(null);
  }

  get canReload(): boolean {
    return this.reloadLatest !== null;
  }
}
