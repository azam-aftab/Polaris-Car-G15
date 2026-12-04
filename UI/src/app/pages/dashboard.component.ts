import { DecimalPipe, NgFor } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { buildCarQueryParams, defaultCarSearchQuery } from '../car-search';
import { CarService } from '../services/car.service';
import { Severity } from '../models';

@Component({
  selector: 'app-dashboard',
  imports: [NgFor, DecimalPipe],
  template: `
    <section class="page-card">
      <div class="page-header">
        <div>
          <p class="section-kicker">Live quality overview</p>
          <h2>Dashboard</h2>
          <p>Track open corrective action risk at a glance with polished severity cards.</p>
        </div>
      </div>

      <div class="summary-grid">
        <button
          *ngFor="let card of severityCards()"
          type="button"
          class="summary-card summary-card--severity"
          (click)="filterBySeverity(card.key)"
        >
          <span class="summary-card__icon" aria-hidden="true">{{ severityIcon(card.key) }}</span>
          <span class="summary-card__label">Severity · {{ card.key }}</span>
          <strong>{{ card.count | number }}</strong>
          <span class="help-text">Open filtered CAR list</span>
        </button>
      </div>
    </section>
  `,
  styles: `
    .section-kicker {
      display: inline-block;
      margin: 0 0 0.75rem;
      padding: 0.35rem 0.75rem;
      border-radius: 999px;
      background: rgba(37, 99, 235, 0.12);
      color: #1d4ed8;
      font-weight: 700;
      font-size: 0.85rem;
      letter-spacing: 0.05em;
      text-transform: uppercase;
    }

    .summary-grid {
      display: grid;
      gap: 1.1rem;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
    }

    .summary-card {
      display: grid;
      gap: 0.5rem;
      text-align: left;
      padding: 1.25rem;
      border-radius: 1.25rem;
      border: 1px solid rgba(191, 219, 254, 0.82);
      background: linear-gradient(180deg, rgba(255, 255, 255, 0.96) 0%, rgba(239, 246, 255, 0.92) 100%);
      color: #0f172a;
      box-shadow: 0 18px 35px rgba(15, 23, 42, 0.08);
    }

    .summary-card strong {
      font-size: 2.4rem;
      line-height: 1;
    }

    .summary-card__icon {
      font-size: 1.5rem;
    }

    .summary-card__label {
      font-weight: 700;
      color: #334155;
    }

    .summary-card--severity {
      border-color: rgba(196, 181, 253, 0.85);
      background: linear-gradient(180deg, rgba(255, 255, 255, 0.98) 0%, rgba(245, 243, 255, 0.94) 100%);
    }
  `
})
export class DashboardComponent {
  private readonly router = inject(Router);
  private readonly carService = inject(CarService);

  protected readonly summary = this.carService.dashboardSummary;
  protected readonly severityCards = computed(() =>
    Object.entries(this.summary().severityCounts).map(([key, count]) => ({ key: key as Severity, count }))
  );

  protected filterBySeverity(severity: Severity): void {
    void this.router.navigate(['/cars'], {
      queryParams: buildCarQueryParams({ ...defaultCarSearchQuery, severity })
    });
  }

  protected severityIcon(severity: Severity): string {
    const icons: Record<Severity, string> = {
      Low: '🟢',
      Medium: '🟡',
      High: '🟠',
      Critical: '🔴'
    };

    return icons[severity];
  }
}
