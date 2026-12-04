import { Component, input } from '@angular/core';
import { NgClass } from '@angular/common';
import { Severity } from '../models';

@Component({
  selector: 'app-severity-badge',
  imports: [NgClass],
  template: `
    <span class="badge" [ngClass]="badgeClass()">
      <span aria-hidden="true">{{ icon() }}</span>
      <span>{{ severity() }} severity</span>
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

    .badge--low { color: #166534; background: #dcfce7; }
    .badge--medium { color: #a16207; background: #fef9c3; }
    .badge--high { color: #c2410c; background: #ffedd5; }
    .badge--critical { color: #991b1b; background: #fee2e2; }
  `
})
export class SeverityBadgeComponent {
  readonly severity = input.required<Severity>();

  readonly badgeClass = () => `badge--${this.severity().toLowerCase()}`;

  readonly icon = () => {
    const icons: Record<Severity, string> = {
      Low: '🟢',
      Medium: '🟡',
      High: '🟠',
      Critical: '🔴'
    };

    return icons[this.severity()];
  };
}
