import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthStore } from '../core/auth.store';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <section class="panel login-panel" aria-labelledby="login-title">
      <p class="eyebrow">Corrective Action Request</p>
      <h1 id="login-title">Sign in</h1>
      <p>Use your provisioned CAR account to continue.</p>
      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="field">
          <label for="username">Username or email</label>
          <input id="username" formControlName="username" autocomplete="username" required />
          @if (form.controls.username.touched && form.controls.username.invalid) {
            <p class="field-error" id="username-error">Enter your username.</p>
          }
        </div>
        <div class="field">
          <label for="password">Password</label>
          <input id="password" type="password" formControlName="password" autocomplete="current-password" required />
          @if (form.controls.password.touched && form.controls.password.invalid) {
            <p class="field-error" id="password-error">Enter your password.</p>
          }
        </div>
        @if (error()) {
          <p class="error-message" role="alert">{{ error() }}</p>
        }
        <button class="primary-button" type="submit" [disabled]="form.invalid || busy()">
          {{ busy() ? 'Signing in…' : 'Sign in' }}
        </button>
      </form>
    </section>
  `,
  styles: `
    .login-panel { width: min(100%, 28rem); margin: 3rem auto; }
    .eyebrow { color: var(--color-accent); font-weight: 700; letter-spacing: .04em; text-transform: uppercase; }
    h1 { margin: .35rem 0; }
    .field { margin: 1rem 0; }
    label { display: block; font-weight: 700; margin-bottom: .35rem; }
    input { width: 100%; }
    .field-error, .error-message { color: var(--color-danger); }
  `,
})
export class LoginComponent {
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    username: ['', [Validators.required, Validators.maxLength(320)]],
    password: ['', [Validators.required, Validators.maxLength(256)]],
  });

  constructor(
    private readonly auth: AuthStore,
    private readonly router: Router,
  ) {}

  async submit(): Promise<void> {
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      const { username, password } = this.form.getRawValue();
      await this.auth.login(username, password);
      await this.router.navigateByUrl('/dashboard');
    } catch (error) {
      const status = (error as { status?: number }).status;
      this.error.set(status === 401
        ? 'The username or password was not accepted.'
        : status === 403
          ? 'This account does not have a CAR role. Contact an administrator.'
          : 'Sign-in failed. Check the server connection and try again.');
    } finally {
      this.busy.set(false);
    }
  }
}
