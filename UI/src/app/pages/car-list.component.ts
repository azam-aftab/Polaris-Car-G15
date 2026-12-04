import { AsyncPipe, DatePipe, NgFor, NgIf } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map, switchMap, tap } from 'rxjs';
import {
  buildCarQueryParams,
  defaultCarSearchQuery,
  parseCarQueryParams,
  severityOptions,
  statusOptions
} from '../car-search';
import { CarSearchQuery } from '../models';
import { SeverityBadgeComponent } from '../components/severity-badge.component';
import { StatusBadgeComponent } from '../components/status-badge.component';
import { CarService } from '../services/car.service';

@Component({
  selector: 'app-car-list',
  imports: [ReactiveFormsModule, AsyncPipe, NgFor, NgIf, RouterLink, StatusBadgeComponent, SeverityBadgeComponent, DatePipe],
  template: `
    <section class="page-card">
      <div class="page-header">
        <div>
          <p class="section-kicker">Search workspace</p>
          <h2>CAR list</h2>
          <p>Server-style filtering, sortable due dates, page-size pagination, and accessible status badges.</p>
        </div>
      </div>

      <form [formGroup]="filtersForm" class="field-grid" (ngSubmit)="applyFilters()">
        <div class="field">
          <label for="status">Status</label>
          <select id="status" formControlName="status">
            <option *ngFor="let option of statuses" [value]="option">{{ option }}</option>
          </select>
        </div>

        <div class="field">
          <label for="severity">Severity</label>
          <select id="severity" formControlName="severity">
            <option *ngFor="let option of severities" [value]="option">{{ option }}</option>
          </select>
        </div>

        <div class="field">
          <label for="plant">Plant</label>
          <select id="plant" formControlName="plant">
            <option value="All">All</option>
            <option *ngFor="let option of plantOptions()" [value]="option">{{ option }}</option>
          </select>
        </div>

        <div class="field">
          <label for="ownerId">Assigned owner</label>
          <select id="ownerId" formControlName="ownerId">
            <option value="All">All</option>
            <option *ngFor="let owner of owners()" [value]="owner.id">{{ owner.name }}</option>
          </select>
        </div>

        <div class="field">
          <label for="sortBy">Sort by</label>
          <select id="sortBy" formControlName="sortBy">
            <option value="dueDate">Due date</option>
            <option value="createdAt">Created date</option>
          </select>
        </div>

        <div class="field">
          <label for="sortDirection">Sort direction</label>
          <select id="sortDirection" formControlName="sortDirection">
            <option value="asc">Ascending</option>
            <option value="desc">Descending</option>
          </select>
        </div>

        <div class="field field--toggle">
          <label for="overdueOnly">Overdue only</label>
          <input id="overdueOnly" type="checkbox" formControlName="overdueOnly" />
          <p class="help-text">Highlights CARs due before today when not closed or cancelled.</p>
        </div>

        <div class="field">
          <label for="pageSize">Page size</label>
          <select id="pageSize" formControlName="pageSize">
            <option value="5">5</option>
            <option value="10">10</option>
            <option value="20">20</option>
          </select>
        </div>
      </form>

      <div class="toolbar" style="margin: 1rem 0;">
        <button type="button" class="primary-button" (click)="applyFilters()">Apply filters</button>
        <button type="button" class="ghost-button" (click)="resetFilters()">Reset</button>
      </div>

      <ng-container *ngIf="result$ | async as result">
        <div class="toolbar" style="justify-content: space-between; margin-bottom: 0.75rem;">
          <p class="help-text">{{ result.total }} result(s) matching the current query.</p>
          <p class="help-text">Page {{ currentQuery.page }} of {{ totalPages(result.total, currentQuery.pageSize) }}</p>
        </div>

        <div class="table-scroll">
          <table>
            <thead>
              <tr>
                <th scope="col">CAR</th>
                <th scope="col">Status</th>
                <th scope="col">Severity</th>
                <th scope="col">Plant</th>
                <th scope="col">Owner</th>
                <th scope="col">Due date</th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let car of result.items" [class.overdue-row]="carService.isOverdue(car)">
                <td>
                  <a [routerLink]="['/cars', car.id]">{{ car.id }}</a>
                  <div>{{ car.title }}</div>
                </td>
                <td><app-status-badge [status]="car.status"></app-status-badge></td>
                <td><app-severity-badge [severity]="car.severity"></app-severity-badge></td>
                <td>{{ car.plant }}</td>
                <td>{{ carService.getUserName(car.assignedOwnerId) }}</td>
                <td>
                  {{ car.dueDate | date: 'mediumDate' }}
                  <div class="error-text" *ngIf="carService.isOverdue(car)">Overdue</div>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <div class="toolbar" style="justify-content: flex-end; margin-top: 1rem;">
          <button type="button" class="ghost-button" (click)="changePage(-1)" [disabled]="currentQuery.page === 1">Previous</button>
          <button
            type="button"
            class="ghost-button"
            (click)="changePage(1)"
            [disabled]="currentQuery.page >= totalPages(result.total, currentQuery.pageSize)"
          >
            Next
          </button>
        </div>
      </ng-container>
    </section>
  `,
  styles: `
    .field--toggle {
      justify-content: end;
    }

    .section-kicker {
      display: inline-block;
      margin: 0 0 0.75rem;
      padding: 0.35rem 0.75rem;
      border-radius: 999px;
      background: rgba(14, 165, 233, 0.12);
      color: #0369a1;
      font-weight: 700;
      font-size: 0.85rem;
      letter-spacing: 0.05em;
      text-transform: uppercase;
    }

    form.field-grid {
      padding: 1rem;
      border-radius: 1.2rem;
      background: rgba(248, 250, 252, 0.78);
      border: 1px solid rgba(226, 232, 240, 0.95);
    }

    .field--toggle input {
      width: 1.2rem;
      height: 1.2rem;
      accent-color: #2563eb;
    }

    .overdue-row {
      background: linear-gradient(90deg, rgba(255, 237, 213, 0.68), rgba(255, 247, 237, 0.88));
    }
  `
})
export class CarListComponent {
  protected readonly carService = inject(CarService);
  protected readonly owners = this.carService.owners;
  protected readonly statuses = statusOptions;
  protected readonly severities = severityOptions;

  private readonly formBuilder = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected currentQuery: CarSearchQuery = defaultCarSearchQuery;
  protected readonly plantOptions = signal<string[]>([]);
  protected readonly filtersForm = this.formBuilder.nonNullable.group({
    status: defaultCarSearchQuery.status,
    severity: defaultCarSearchQuery.severity,
    plant: defaultCarSearchQuery.plant,
    ownerId: defaultCarSearchQuery.ownerId,
    overdueOnly: defaultCarSearchQuery.overdueOnly,
    sortBy: defaultCarSearchQuery.sortBy,
    sortDirection: defaultCarSearchQuery.sortDirection,
    pageSize: defaultCarSearchQuery.pageSize
  });

  protected readonly result$ = this.route.queryParams.pipe(
    map((params) => parseCarQueryParams(params)),
    map((query) => {
      this.currentQuery = query;
      this.filtersForm.patchValue(
        {
          status: query.status,
          severity: query.severity,
          plant: query.plant,
          ownerId: query.ownerId,
          overdueOnly: query.overdueOnly,
          sortBy: query.sortBy,
          sortDirection: query.sortDirection,
          pageSize: query.pageSize
        },
        { emitEvent: false }
      );
      return query;
    }),
    switchMap((query) => this.carService.searchCars(query)),
    tap((result) => this.plantOptions.set(result.availablePlants))
  );

  protected applyFilters(): void {
    const formValue = this.filtersForm.getRawValue();
    const nextQuery: CarSearchQuery = {
      ...this.currentQuery,
      ...formValue,
      page: 1,
      pageSize: Number(formValue.pageSize)
    };

    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: buildCarQueryParams(nextQuery)
    });
  }

  protected resetFilters(): void {
    this.filtersForm.reset(defaultCarSearchQuery);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: buildCarQueryParams(defaultCarSearchQuery)
    });
  }

  protected changePage(delta: number): void {
    const nextPage = Math.max(1, this.currentQuery.page + delta);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: buildCarQueryParams({ ...this.currentQuery, page: nextPage })
    });
  }

  protected totalPages(total: number, pageSize: number): number {
    return Math.max(1, Math.ceil(total / pageSize));
  }
}
