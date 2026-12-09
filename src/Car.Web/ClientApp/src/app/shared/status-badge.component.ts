import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `
    <span class="badge" [class]="badgeClass()">
      <span aria-hidden="true">{{ icon() }}</span>
      <span>{{ value() }}</span>
    </span>
  `,
  styles: `
    .badge { display: inline-flex; align-items: center; gap: .4rem; border: 1px solid currentColor; border-radius: 999px; padding: .2rem .65rem; font-size: .85rem; font-weight: 700; }
    .status-open, .status-correctiveaction, .severity-medium { color: #174b84; background: #e8f1fb; }
    .status-draft, .status-containment, .status-rootcauseanalysis, .severity-low { color: #285d38; background: #e8f5eb; }
    .status-verification, .severity-high { color: #714200; background: #fff3d4; }
    .status-closed, .severity-critical { color: #7e2424; background: #fde9e8; }
    .status-cancelled { color: #424a52; background: #edf0f2; }
  `,
})
export class StatusBadgeComponent {
  readonly value = input.required<string>();
  readonly kind = input<'status' | 'severity'>('status');
  readonly icon = computed(() => {
    const value = this.value();
    if (value === 'Closed' || value === 'Low') return '✓';
    if (value === 'Cancelled' || value === 'Critical') return '×';
    if (value === 'High' || value === 'Verification') return '!';
    if (value === 'Medium' || value === 'Open' || value === 'CorrectiveAction') return '●';
    return '◆';
  });
  readonly badgeClass = computed(() => {
    const normalized = this.value().toLowerCase();
    return `${this.kind()}-${normalized}`;
  });
}
