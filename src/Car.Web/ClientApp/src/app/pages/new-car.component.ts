import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CarApiService } from '../core/car-api.service';
import { CarSource, CarSeverity } from '../core/models';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <p class="eyebrow"><a routerLink="/cars">CAR List</a> / New</p>
    <h1>New CAR</h1>
    <p>Start a draft. Assign an owner and approver before opening it.</p>
    <form class="panel form-grid" [formGroup]="form" (ngSubmit)="submit()">
      <div class="field full-width">
        <label for="title">Title</label>
        <input id="title" formControlName="title" maxlength="200" required />
        @if (form.controls.title.touched && form.controls.title.invalid) { <p class="field-error">Enter a title (up to 200 characters).</p> }
      </div>
      <div class="field full-width">
        <label for="description">Description</label>
        <textarea id="description" rows="5" formControlName="description" maxlength="4000" required></textarea>
        @if (form.controls.description.touched && form.controls.description.invalid) { <p class="field-error">Enter a description (up to 4,000 characters).</p> }
      </div>
      <div class="field">
        <label for="source">Source</label>
        <select id="source" formControlName="source">
          @for (source of sources; track source) { <option [value]="source">{{ sourceLabel(source) }}</option> }
        </select>
      </div>
      <div class="field">
        <label for="severity">Severity</label>
        <select id="severity" formControlName="severity">
          @for (severity of severities; track severity) { <option [value]="severity">{{ severity }}</option> }
        </select>
      </div>
      <div class="field">
        <label for="plant">Plant</label><input id="plant" formControlName="plant" maxlength="200" required />
      </div>
      <div class="field">
        <label for="line">Production line (optional)</label><input id="line" formControlName="line" maxlength="200" />
      </div>
      <div class="field">
        <label for="part-number">Part number (optional)</label><input id="part-number" formControlName="partNumber" maxlength="100" />
      </div>
      @if (error()) { <p class="error-message full-width" role="alert">{{ error() }}</p> }
      <div class="form-actions full-width">
        <a class="secondary-button link-button" routerLink="/cars">Cancel</a>
        <button class="primary-button" type="submit" [disabled]="form.invalid || busy()">{{ busy() ? 'Creating…' : 'Create draft' }}</button>
      </div>
    </form>
  `,
})
export class NewCarComponent {
  readonly sources: CarSource[] = ['InternalAudit', 'CustomerComplaint', 'ProductionNonconformance', 'Supplier'];
  readonly severities: CarSeverity[] = ['Low', 'Medium', 'High', 'Critical'];
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.maxLength(4000)]],
    source: ['InternalAudit' as CarSource, Validators.required],
    severity: ['Low' as CarSeverity, Validators.required],
    plant: ['', [Validators.required, Validators.maxLength(200)]],
    line: ['', Validators.maxLength(200)],
    partNumber: ['', Validators.maxLength(100)],
  });

  constructor(
    private readonly api: CarApiService,
    private readonly router: Router,
  ) {}

  sourceLabel(source: CarSource): string {
    return source === 'ProductionNonconformance' ? 'Production nonconformance' : source.replace(/([a-z])([A-Z])/g, '$1 $2');
  }

  submit(): void {
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    const value = this.form.getRawValue();
    this.api.createCar({
      ...value,
      line: value.line || null,
      partNumber: value.partNumber || null,
    }).subscribe({
      next: (car) => void this.router.navigate(['/cars', car.id]),
      error: (error: { status?: number }) => {
        this.error.set(error.status === 403
          ? 'Your account cannot create CARs. The Initiator role is required.'
          : 'The CAR could not be created. Check the fields and try again.');
        this.busy.set(false);
      },
    });
  }
}
