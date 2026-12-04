import { NgFor, NgIf } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { CarService } from '../services/car.service';
import { LiveAnnouncerService } from '../services/live-announcer.service';
import { Severity } from '../models';

@Component({
  selector: 'app-create-car',
  imports: [ReactiveFormsModule, NgFor, NgIf],
  template: `
    <section class="page-card">
      <div class="page-header">
        <div>
          <p class="section-kicker">New corrective action</p>
          <h2>Create CAR</h2>
          <p>Fast intake form with clear validation feedback. Saves as Draft and redirects to the detail workflow.</p>
          <p class="required-fields-note">Fields marked with <span class="required-indicator" aria-hidden="true">*</span> are mandatory.</p>
        </div>
      </div>

      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="field-grid">
          <div class="field">
            <label for="title">Title <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="title" type="text" formControlName="title" />
            <p class="error-text" *ngIf="isInvalid('title')">Title is required.</p>
          </div>

          <div class="field">
            <label for="source">Source <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="source" type="text" formControlName="source" />
            <p class="error-text" *ngIf="isInvalid('source')">Source is required.</p>
          </div>

          <div class="field">
            <label for="severity">Severity</label>
            <select id="severity" formControlName="severity">
              <option *ngFor="let item of severities" [value]="item">{{ item }}</option>
            </select>
          </div>

          <div class="field">
            <label for="plant">Plant <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="plant" type="text" formControlName="plant" />
            <p class="error-text" *ngIf="isInvalid('plant')">Plant is required.</p>
          </div>

          <div class="field">
            <label for="line">Line <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="line" type="text" formControlName="line" />
            <p class="error-text" *ngIf="isInvalid('line')">Line is required.</p>
          </div>

          <div class="field">
            <label for="partNumber">Part number <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="partNumber" type="text" formControlName="partNumber" />
            <p class="error-text" *ngIf="isInvalid('partNumber')">Part number is required.</p>
          </div>

          <div class="field">
            <label for="dueDate">Due date <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <input id="dueDate" type="date" formControlName="dueDate" />
            <p class="error-text" *ngIf="isInvalid('dueDate')">Due date is required.</p>
          </div>

          <div class="field">
            <label for="assignedOwnerId">Assigned owner <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
            <select id="assignedOwnerId" formControlName="assignedOwnerId">
              <option value="">Select owner</option>
              <option *ngFor="let owner of owners()" [value]="owner.id">{{ owner.name }}</option>
            </select>
            <p class="error-text" *ngIf="isInvalid('assignedOwnerId')">Assigned owner is required.</p>
          </div>
        </div>

        <div class="field" style="margin-top: 1rem;">
          <label for="description">Description <span class="required-indicator" aria-hidden="true">*</span><span class="sr-only">required</span></label>
          <textarea id="description" formControlName="description"></textarea>
          <p class="error-text" *ngIf="isInvalid('description')">Description is required.</p>
        </div>

        <p class="error-text" *ngIf="submitError()">{{ submitError() }}</p>

        <div class="toolbar" style="margin-top: 1rem;">
          <button type="submit" class="primary-button">Save draft</button>
        </div>
      </form>
    </section>
  `,
  styles: `
    .section-kicker {
      display: inline-block;
      margin: 0 0 0.75rem;
      padding: 0.35rem 0.75rem;
      border-radius: 999px;
      background: rgba(22, 163, 74, 0.12);
      color: #15803d;
      font-weight: 700;
      font-size: 0.85rem;
      letter-spacing: 0.05em;
      text-transform: uppercase;
    }

    form {
      padding: 1rem;
      border-radius: 1.2rem;
      background: rgba(248, 250, 252, 0.78);
      border: 1px solid rgba(226, 232, 240, 0.95);
    }
  `
})
export class CreateCarComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly carService = inject(CarService);
  private readonly router = inject(Router);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  protected readonly severities: Severity[] = ['Low', 'Medium', 'High', 'Critical'];
  protected readonly owners = this.carService.owners;
  protected readonly submitError = signal('');
  protected readonly form = this.formBuilder.nonNullable.group({
    title: ['', Validators.required],
    description: ['', Validators.required],
    source: ['', Validators.required],
    severity: 'Medium' as Severity,
    plant: ['', Validators.required],
    line: ['', Validators.required],
    partNumber: ['', Validators.required],
    dueDate: ['', Validators.required],
    assignedOwnerId: ['', Validators.required]
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.submitError.set('Complete the required fields before saving the draft.');
      this.liveAnnouncer.announce('Create CAR validation failed.');
      return;
    }

    const validation = this.authService.validateCurrentSession();
    if (!validation.ok) {
      this.submitError.set(validation.message);
      this.liveAnnouncer.announce(validation.message);
      return;
    }

    const value = this.form.getRawValue();
    this.carService.createDraftCar({
      ...value,
      initiatorId: validation.user.id,
      rootCause: '',
      correctiveAction: '',
      validationPlan: '',
      closureNotes: ''
    }).subscribe((createdCar) => {
      this.submitError.set('');
      this.liveAnnouncer.announce(`Draft ${createdCar.id} created successfully.`);
      void this.router.navigate(['/cars', createdCar.id]);
    });
  }

  protected isInvalid(controlName: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[controlName];
    return control.invalid && (control.dirty || control.touched);
  }
}
