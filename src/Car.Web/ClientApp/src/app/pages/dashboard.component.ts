import { Component, OnDestroy, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CarApiService } from '../core/car-api.service';
import { ConflictStore } from '../core/conflict.store';
import { CarSeverity, CarStatus, CarSummary } from '../core/models';

@Component({
  standalone: true,
  imports: [RouterLink],
  template: `
    <section class="page-heading">
      <div>
        <p class="eyebrow">Overview</p>
        <h1>CAR Dashboard</h1>
        <p>Current corrective action workload and priorities.</p>
      </div>
      <a class="primary-button link-button" routerLink="/cars/new">Create a CAR</a>
    </section>
    @if (error()) { <p class="error-message" role="alert">{{ error() }}</p> }
    @if (summary(); as data) {
      <section aria-labelledby="status-heading">
        <h2 id="status-heading">By status</h2>
        <div class="metric-grid">
          @for (status of statuses; track status) {
            <a class="metric-card" [routerLink]="['/cars']" [queryParams]="{ status: status }">
              <span>{{ statusLabel(status) }}</span>
              <strong>{{ data.byStatus[status] }}</strong>
            </a>
          }
          <a class="metric-card overdue-card" routerLink="/cars" [queryParams]="{ overdue: true }">
            <span>Overdue</span><strong>{{ data.overdueCount }}</strong>
          </a>
        </div>
      </section>
      <section aria-labelledby="severity-heading">
        <h2 id="severity-heading">By severity</h2>
        <div class="metric-grid">
          @for (severity of severities; track severity) {
            <a class="metric-card" [routerLink]="['/cars']" [queryParams]="{ severity: severity }">
              <span>{{ severity }}</span>
              <strong>{{ data.bySeverity[severity] }}</strong>
            </a>
          }
        </div>
      </section>
    } @else if (!error()) {
      <p role="status">Loading dashboard…</p>
    }
  `,
})
export class DashboardComponent implements OnInit, OnDestroy {
  readonly summary = signal<CarSummary | null>(null);
  readonly error = signal<string | null>(null);
  readonly statuses: CarStatus[] = [
    'Draft', 'Open', 'Containment', 'RootCauseAnalysis',
    'CorrectiveAction', 'Verification', 'Closed', 'Cancelled',
  ];
  readonly severities: CarSeverity[] = ['Low', 'Medium', 'High', 'Critical'];
  private readonly reloadLatest = () => this.load();

  constructor(private readonly api: CarApiService, private readonly conflicts: ConflictStore) {}

  ngOnInit(): void {
    this.conflicts.registerReload(this.reloadLatest);
    this.load();
  }

  ngOnDestroy(): void {
    this.conflicts.clearReload(this.reloadLatest);
  }

  statusLabel(status: CarStatus): string {
    return status === 'RootCauseAnalysis' ? 'Root cause analysis' : status;
  }

  private load(): void {
    this.error.set(null);
    this.api.getSummary().subscribe({
      next: (summary) => this.summary.set(summary),
      error: () => this.error.set('Dashboard data could not be loaded. Try again.'),
    });
  }
}
