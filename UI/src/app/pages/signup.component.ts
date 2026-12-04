import { NgFor, NgIf } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { LiveAnnouncerService } from '../services/live-announcer.service';
import { UserRole } from '../models';

type SignupFormValue = {
  name: string;
  email: string;
  plant: string;
  role: UserRole;
  password: string;
  confirmPassword: string;
};

const passwordMatchValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value as Partial<SignupFormValue> | null;
  const password = value?.password;
  const confirmPassword = value?.confirmPassword;

  if (!password || !confirmPassword) {
    return null;
  }

  return password === confirmPassword ? null : { passwordMismatch: true };
};

@Component({
  selector: 'app-signup',
  imports: [ReactiveFormsModule, NgFor, NgIf, RouterLink],
  template: `
    <section class="signup-layout">
      <article class="page-card signup-card">
        <div class="page-header">
          <div>
            <p class="eyebrow-alt">Create account</p>
            <h2>Sign up for CAR workflow</h2>
            <p>Register a role-based account and start a validated JWT-style session immediately after sign-up.</p>
          </div>
        </div>

        <p class="required-fields-note">Fields marked with <span class="required-indicator" aria-hidden="true">*</span> are mandatory.</p>

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div class="field-grid">
            <div class="field">
              <label for="name">Full name <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <input id="name" type="text" formControlName="name" autocomplete="name" />
              <p class="error-text" *ngIf="isInvalid('name')">Full name is required.</p>
            </div>

            <div class="field">
              <label for="email">Email address <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <input id="email" type="email" formControlName="email" autocomplete="email" />
              <p class="error-text" *ngIf="isInvalid('email')">Enter a valid email address.</p>
            </div>

            <div class="field">
              <label for="plant">Plant <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <input id="plant" type="text" formControlName="plant" autocomplete="organization" />
              <p class="error-text" *ngIf="isInvalid('plant')">Plant is required.</p>
            </div>

            <div class="field">
              <label for="role">Role <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <select id="role" formControlName="role">
                <option *ngFor="let role of roles" [value]="role">{{ role }}</option>
              </select>
            </div>

            <div class="field">
              <label for="password">Password <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <input id="password" type="password" formControlName="password" autocomplete="new-password" />
              <p class="error-text" *ngIf="passwordInvalid()">Use at least 8 characters.</p>
            </div>

            <div class="field">
              <label for="confirmPassword">Confirm password <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
              <input id="confirmPassword" type="password" formControlName="confirmPassword" autocomplete="new-password" />
              <p class="error-text" *ngIf="confirmPasswordInvalid()">Confirm your password.</p>
            </div>
          </div>

          <p class="error-text" *ngIf="form.hasError('passwordMismatch') && (form.dirty || form.touched)">Passwords must match.</p>
          <p class="error-text" *ngIf="submitError()">{{ submitError() }}</p>
          <p class="help-text" aria-live="polite">{{ announcement() }}</p>

          <div class="toolbar actions">
            <button type="submit" class="primary-button">Create account</button>
            <a routerLink="/login" class="ghost-link">Back to sign in</a>
          </div>
        </form>
      </article>

      <article class="page-card signup-benefits">
        <h3>What happens after sign-up?</h3>
        <ul>
          <li>Your profile is saved locally in the browser for this demo.</li>
          <li>A JWT-style session token is generated and validated in route guards.</li>
          <li>Your new account becomes available in CAR owner selection lists.</li>
        </ul>
      </article>
    </section>
  `,
  styles: `
    .signup-layout {
      display: grid;
      gap: 1.25rem;
      grid-template-columns: 1.5fr 1fr;
      align-items: start;
    }

    .signup-card form {
      padding: 1rem;
      border-radius: 1.2rem;
      background: rgba(248, 250, 252, 0.78);
      border: 1px solid rgba(226, 232, 240, 0.95);
    }

    .signup-benefits h3 {
      margin-top: 0;
    }

    .signup-benefits ul {
      margin: 0;
      padding-left: 1.2rem;
      color: #334155;
      display: grid;
      gap: 0.85rem;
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

    .actions {
      margin-top: 1rem;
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

    @media (max-width: 900px) {
      .signup-layout {
        grid-template-columns: 1fr;
      }
    }
  `
})
export class SignupComponent {
  private readonly authService = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  protected readonly roles: UserRole[] = ['CarInitiator', 'CarOwner', 'QualityEngineer', 'Approver'];
  protected readonly submitError = signal('');
  protected readonly announcement = this.liveAnnouncer.message;
  protected readonly form = this.formBuilder.nonNullable.group(
    {
      name: ['', Validators.required],
      email: ['', [Validators.required, Validators.email]],
      plant: ['', Validators.required],
      role: 'CarInitiator' as UserRole,
      password: ['', [Validators.required, Validators.minLength(8)]],
      confirmPassword: ['', Validators.required]
    },
    { validators: passwordMatchValidator }
  );

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.submitError.set('Fix the validation messages before creating your account.');
      this.liveAnnouncer.announce('Sign-up validation failed.');
      return;
    }

    const value = this.form.getRawValue();
    this.authService.signUp({
      name: value.name,
      email: value.email,
      plant: value.plant,
      role: value.role,
      password: value.password
    }).subscribe((result) => {
      if (!result.ok) {
        this.submitError.set(result.message);
        this.liveAnnouncer.announce(result.message);
        return;
      }

      this.submitError.set('');
      this.liveAnnouncer.announce(`Account created for ${result.user.name}.`);
      void this.router.navigate(['/dashboard']);
    });
  }

  protected isInvalid(controlName: 'name' | 'email' | 'plant'): boolean {
    const control = this.form.controls[controlName];
    return control.invalid && (control.dirty || control.touched);
  }

  protected passwordInvalid(): boolean {
    const control = this.form.controls.password;
    return control.invalid && (control.dirty || control.touched);
  }

  protected confirmPasswordInvalid(): boolean {
    const control = this.form.controls.confirmPassword;
    return control.invalid && (control.dirty || control.touched);
  }
}
