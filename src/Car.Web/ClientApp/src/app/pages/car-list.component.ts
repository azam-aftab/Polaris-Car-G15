import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { CarApiService } from '../core/car-api.service';
import { ConflictStore } from '../core/conflict.store';
import { CarSeverity, CarStatus, PagedCars } from '../core/models';
import { StatusBadgeComponent } from '../shared/status-badge.component';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, StatusBadgeComponent],
  template: `
    <section class="page-heading">
      <div><p class="eyebrow">Work queue</p><h1>CAR List</h1><p>Filter and sort corrective action requests.</p></div>
      <a class="primary-button link-button" routerLink="/cars/new">Create a CAR</a>
    </section>
    <form class="filter-panel" [formGroup]="filters" (ngSubmit)="applyFilters()">
      <div class="field">
        <label for="search">Search CAR number, title, or part</label>
        <input id="search" formControlName="search" autocomplete="off" />
      </div>
      <div class="field">
        <label for="filter-status">Status</label>
        <select id="filter-status" formControlName="status">
          <option value="">All statuses</option>
          @for (status of statuses; track status) { <option [value]="status">{{ label(status) }}</option> }
        </select>
      </div>
      <div class="field">
        <label for="filter-severity">Severity</label>
        <select id="filter-severity" formControlName="severity">
          <option value="">All severities</option>
          @for (severity of severities; track severity) { <option [value]="severity">{{ severity }}</option> }
        </select>
      </div>
      <div class="field">
        <label for="filter-plant">Plant</label><input id="filter-plant" formControlName="plant" />
      </div>
      <div class="field">
        <label for="sort-by">Sort by</label>
        <select id="sort-by" formControlName="sortBy">
          <option value="createdAt">Created date</option><option value="dueDate">Due date</option>
        </select>
      </div>
      <div class="field">
        <label for="sort-direction">Sort direction</label>
        <select id="sort-direction" formControlName="sortDirection">
          <option value="desc">Newest first</option><option value="asc">Oldest first</option>
        </select>
      </div>
      <div class="field checkbox-field">
        <input id="filter-overdue" type="checkbox" formControlName="overdue" />
        <label for="filter-overdue">Overdue only</label>
      </div>
      <button class="secondary-button" type="submit">Apply filters</button>
    </form>
    @if (error()) { <p class="error-message" role="alert">{{ error() }}</p> }
    @if (result(); as page) {
      <div class="table-wrap">
        <table>
          <caption>{{ page.totalCount }} CARs found</caption>
          <thead><tr><th scope="col">CAR number</th><th scope="col">Title</th><th scope="col">Status</th><th scope="col">Severity</th><th scope="col">Plant</th><th scope="col">Due date</th></tr></thead>
          <tbody>
            @for (car of page.items; track car.id) {
              <tr>
                <td><a [routerLink]="['/cars', car.id]">{{ car.number }}</a></td>
                <td>{{ car.title || 'Untitled' }}</td>
                <td><app-status-badge [value]="car.status" /></td>
                <td><app-status-badge [value]="car.severity" kind="severity" /></td>
                <td>{{ car.plant || '—' }}</td>
                <td>{{ car.dueDate || '—' }}</td>
              </tr>
            } @empty {
              <tr><td colspan="6">No CARs match these filters.</td></tr>
            }
          </tbody>
        </table>
      </div>
      <nav class="pagination" aria-label="CAR list pages">
        <button class="secondary-button" type="button" (click)="changePage(page.page - 1)" [disabled]="page.page <= 1">Previous page</button>
        <span>Page {{ page.page }} of {{ pageCount(page.totalCount, page.pageSize) }}</span>
        <button class="secondary-button" type="button" (click)="changePage(page.page + 1)" [disabled]="page.page >= pageCount(page.totalCount, page.pageSize)">Next page</button>
      </nav>
    } @else if (!error()) {
      <p role="status">Loading CARs…</p>
    }
  `,
})
export class CarListComponent implements OnInit, OnDestroy {
  readonly result = signal<PagedCars | null>(null);
  readonly error = signal<string | null>(null);
  readonly statuses: CarStatus[] = [
    'Draft', 'Open', 'Containment', 'RootCauseAnalysis',
    'CorrectiveAction', 'Verification', 'Closed', 'Cancelled',
  ];
  readonly severities: CarSeverity[] = ['Low', 'Medium', 'High', 'Critical'];
  readonly filters = inject(FormBuilder).nonNullable.group({
    search: '',
    status: '',
    severity: '',
    plant: '',
    overdue: false,
    sortBy: 'createdAt',
    sortDirection: 'desc',
  });
  private page = 1;
  private readonly reloadLatest = () => this.load();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly api: CarApiService,
    private readonly conflicts: ConflictStore,
  ) {}

  ngOnInit(): void {
    const query = this.route.snapshot.queryParamMap;
    this.filters.patchValue({
      status: query.get('status') ?? '',
      severity: query.get('severity') ?? '',
      overdue: query.get('overdue') === 'true',
    });
    this.conflicts.registerReload(this.reloadLatest);
    this.load();
  }

  ngOnDestroy(): void {
    this.conflicts.clearReload(this.reloadLatest);
  }

  label(status: CarStatus): string {
    return status === 'RootCauseAnalysis' ? 'Root cause analysis' : status;
  }

  applyFilters(): void {
    this.page = 1;
    this.load();
  }

  changePage(page: number): void {
    this.page = page;
    this.load();
  }

  pageCount(total: number, size: number): number {
    return Math.max(1, Math.ceil(total / size));
  }

  private load(): void {
    const value = this.filters.getRawValue();
    this.error.set(null);
    this.api.getCars({
      search: value.search || undefined,
      status: value.status ? value.status as CarStatus : undefined,
      severity: value.severity ? value.severity as CarSeverity : undefined,
      plant: value.plant || undefined,
      overdue: value.overdue ? true : undefined,
      sortBy: value.sortBy as 'createdAt' | 'dueDate',
      sortDirection: value.sortDirection as 'asc' | 'desc',
      page: this.page,
      pageSize: 20,
    }).subscribe({
      next: (result) => this.result.set(result),
      error: () => this.error.set('The CAR list could not be loaded. Try again.'),
    });
  }
}
