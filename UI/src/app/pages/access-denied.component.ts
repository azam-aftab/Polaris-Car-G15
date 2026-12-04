import { NgIf } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { LiveAnnouncerService } from '../services/live-announcer.service';

@Component({
  selector: 'app-access-denied',
  imports: [RouterLink, NgIf],
  template: `
    <section class="page-card denied-card">
      <div class="page-header">
        <div>
          <p class="eyebrow-alt">403 access denied</p>
          <h2>Role assignment required</h2>
          <p>This demo blocks users without CAR roles from entering the application pages.</p>
        </div>
      </div>

      <div class="message-panel">
        <span class="message-panel__icon" aria-hidden="true">🛡️</span>
        <div>
          <strong>Access is limited to assigned CAR roles.</strong>
          <p class="help-text">Switch to another account to continue with dashboard, CAR creation, and workflow actions.</p>
        </div>
      </div>

      <p *ngIf="currentUser() as user">
        Signed in as <strong>{{ user.name }}</strong> with role set:
        <strong>{{ user.roles.length ? user.roles.join(', ') : 'none' }}</strong>.
      </p>

      <p class="help-text">Sign out and use another demo account to continue.</p>

      <div class="toolbar">
        <button type="button" class="primary-button" (click)="switchAccount()">Switch account</button>
        <a routerLink="/login" class="ghost-link">Back to login</a>
      </div>
    </section>
  `,
  styles: `
    .denied-card {
      max-width: 720px;
      margin: 0 auto;
    }

    .message-panel {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: 1rem;
      align-items: start;
      margin-bottom: 1rem;
      padding: 1rem;
      border-radius: 1.1rem;
      background: linear-gradient(180deg, rgba(254, 242, 242, 0.95), rgba(255, 255, 255, 0.95));
      border: 1px solid rgba(254, 202, 202, 0.95);
    }

    .message-panel__icon {
      font-size: 1.6rem;
      line-height: 1;
    }

    .eyebrow-alt {
      display: inline-block;
      margin: 0 0 0.5rem;
      background: #fee2e2;
      color: #991b1b;
      padding: 0.35rem 0.7rem;
      border-radius: 999px;
      font-weight: 700;
      font-size: 0.875rem;
    }

    .ghost-link {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      text-decoration: none;
      border: 1px solid #cbd5e1;
      border-radius: 0.85rem;
      padding: 0.8rem 1.1rem;
      color: #0f172a;
      font-weight: 700;
      background: #fff;
    }
  `
})
export class AccessDeniedComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  protected readonly currentUser = this.authService.currentUser;

  protected switchAccount(): void {
    this.authService.signOut();
    this.liveAnnouncer.announce('Signed out. Choose another demo account.');
    void this.router.navigate(['/login']);
  }
}
