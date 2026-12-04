import { Component, input } from '@angular/core';
import { NgClass } from '@angular/common';
import { CarStatus } from '../models';

@Component({
  selector: 'app-status-badge',
  imports: [NgClass],
  template: `
    <span class="badge" [ngClass]="badgeClass()">
      <span aria-hidden="true">{{ icon() }}</span>
      <span>{{ status() }}</span>
    </span>
  `,
  styles: `
    .badge {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      border-radius: 999px;
      padding: 0.45rem 0.8rem;
      font-size: 0.875rem;
      font-weight: 700;
      border: 1px solid currentColor;
      box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.45);
    }

    .badge--draft { color: #475569; background: #f8fafc; }
    .badge--open { color: #1d4ed8; background: #dbeafe; }
    .badge--root-cause { color: #0f766e; background: #ccfbf1; }
    .badge--corrective-action { color: #7c3aed; background: #ede9fe; }
    .badge--validation { color: #b45309; background: #fef3c7; }
    .badge--closed { color: #166534; background: #dcfce7; }
    .badge--cancelled { color: #991b1b; background: #fee2e2; }
  `
})
export class StatusBadgeComponent {
  readonly status = input.required<CarStatus>();

  readonly badgeClass = () => `badge--${this.status().toLowerCase().replace(/\s+/g, '-')}`;

  readonly icon = () => {
    const icons: Record<CarStatus, string> = {
      Draft: '📝',
      Open: '📂',
      'Root Cause': '🧩',
      'Corrective Action': '🛠️',
      Validation: '✅',
      Closed: '✔️',
      Cancelled: '⛔'
    };

    return icons[this.status()];
  };
}
