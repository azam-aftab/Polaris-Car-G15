import { NgFor, NgIf } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { LiveAnnouncerService } from '../services/live-announcer.service';
import { User } from '../models';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, NgFor, NgIf, RouterLink],
  template: `
    <section class="login-layout">
      <article class="page-card login-card">
        <div class="page-header">
          <div>
            <p class="eyebrow-alt">Welcome back</p>
            <h2>Sign in to CAR workflow</h2>
            <p>Use a demo account or create your own role-based account with a validated JWT-style session.</p>
            <div class="hero-points">
              <span>Fast CAR intake</span>
              <span>Role-based workflow</span>
              <span>JWT-style session validation</span>
            </div>
          </div>
        </div>

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div class="field-grid">
            <div class="field">
              <label for="email">Email address</label>
              <input id="email" type="email" formControlName="email" autocomplete="username" />
              <p class="error-text" *ngIf="isInvalid('email')">Enter a valid email address.</p>
            </div>

            <div class="field">
              <label for="password">Password</label>
              <input id="password" type="password" formControlName="password" autocomplete="current-password" />
              <p class="error-text" *ngIf="isInvalid('password')">Password is required.</p>
            </div>
          </div>

          <p class="error-text" *ngIf="submitError()">{{ submitError() }}</p>
          <p class="help-text" aria-live="polite">{{ announcement() }}</p>

          <div class="toolbar actions">
            <button type="submit" class="primary-button">Sign in</button>
            <button type="button" class="ghost-button" (click)="useDemo(authService.demoUsers[0])">Use initiator demo</button>
          </div>

          <p class="help-text auth-switch">
            Need a new account?
            <a routerLink="/signup">Create a sign-up profile</a>
          </p>
        </form>
      </article>

      <article class="page-card demo-card">
        <div class="demo-card__header">
          <h3>Demo credentials</h3>
          <p class="help-text">Tap any card to auto-fill the login form.</p>
        </div>
        <ul class="credential-list">
          <li *ngFor="let user of authService.demoUsers">
            <button type="button" class="credential-button" (click)="useDemo(user)">
              <span class="credential-button__title">{{ user.name }}</span>
              <span>{{ user.email }}</span>
              <span>{{ user.roles.length ? user.roles.join(', ') : 'No roles assigned' }}</span>
              <span>Password: {{ user.password }}</span>
            </button>
          </li>
        </ul>
      </article>
    </section>
  `,
  styles: `
    .login-layout {
      display: grid;
      gap: 1.25rem;
      grid-template-columns: 1.4fr 1fr;
      align-items: start;
    }

    .login-card,
    .demo-card {
      min-height: 100%;
    }

    .login-card {
      position: relative;
      overflow: hidden;
    }

    .login-card::after {
      content: '';
      position: absolute;
      inset: auto -60px -60px auto;
      width: 180px;
      height: 180px;
      border-radius: 50%;
      background: radial-gradient(circle, rgba(37, 99, 235, 0.14), transparent 70%);
      pointer-events: none;
    }

    .eyebrow-alt {
      display: inline-block;
      margin: 0 0 0.5rem;
      background: #dbeafe;
      color: #1d4ed8;
      padding: 0.35rem 0.7rem;
      border-radius: 999px;
      font-weight: 700;
      font-size: 0.875rem;
    }

    .hero-points {
      display: flex;
      flex-wrap: wrap;
      gap: 0.65rem;
      margin-top: 1rem;
    }

    .hero-points span {
      padding: 0.45rem 0.75rem;
      border-radius: 999px;
      background: rgba(255, 255, 255, 0.85);
      border: 1px solid rgba(191, 219, 254, 0.9);
      color: #1e3a8a;
      font-size: 0.9rem;
      font-weight: 600;
    }

    .demo-card__header {
      margin-bottom: 1rem;
    }

    .demo-card__header h3 {
      margin: 0 0 0.25rem;
    }

    .actions {
      margin-top: 1rem;
    }

    .auth-switch {
      margin-top: 1rem;
    }

    .credential-list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: 0.75rem;
    }

    .credential-button {
      width: 100%;
      text-align: left;
      display: grid;
      gap: 0.25rem;
      padding: 1rem;
      border-radius: 1.1rem;
      border: 1px solid rgba(191, 219, 254, 0.88);
      background: linear-gradient(180deg, rgba(255, 255, 255, 0.96), rgba(239, 246, 255, 0.88));
      color: #0f172a;
      box-shadow: 0 14px 28px rgba(15, 23, 42, 0.06);
    }

    .credential-button__title {
      font-weight: 700;
    }

    @media (max-width: 900px) {
      .login-layout {
        grid-template-columns: 1fr;
      }
    }
  `
})
export class LoginComponent {
  protected readonly authService = inject(AuthService);

  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  protected readonly submitError = signal('');
  protected readonly announcement = this.liveAnnouncer.message;
  protected readonly form = this.formBuilder.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required]
  });

  protected useDemo(user: User): void {
    this.form.patchValue({ email: user.email, password: user.password });
    this.submitError.set('');
    this.liveAnnouncer.announce(`Loaded credentials for ${user.name}.`);
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.submitError.set('Fix the validation messages before signing in.');
      this.liveAnnouncer.announce('Sign-in validation failed.');
      return;
    }

    const credentials = this.form.getRawValue();
    this.authService.signIn(credentials.email ?? '', credentials.password ?? '').subscribe((result) => {
      if (!result.ok) {
        this.submitError.set(result.message);
        this.liveAnnouncer.announce(result.message);
        return;
      }

      this.submitError.set('');
      this.liveAnnouncer.announce(`Signed in as ${result.user.name}.`);
      const redirectTo = this.route.snapshot.queryParamMap.get('redirectTo') ?? '/dashboard';
      void this.router.navigateByUrl(redirectTo);
    });
  }

  protected isInvalid(controlName: 'email' | 'password'): boolean {
    const control = this.form.controls[controlName];
    return control.invalid && (control.dirty || control.touched);
  }
}
