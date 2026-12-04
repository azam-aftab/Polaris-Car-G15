import { Injectable, computed, inject, signal } from '@angular/core';
import { delay, map, of } from 'rxjs';
import { emptyDashboardSummary, initialCars } from '../data/mock-data';
import {
  Attachment,
  Car,
  CarSearchQuery,
  CarSearchResult,
  CarStatus,
  DashboardSummary,
  HistoryEntry,
  TransitionDefinition,
  User
} from '../models';
import { AuthService } from './auth.service';

const terminalStatuses: CarStatus[] = ['Closed', 'Cancelled'];

@Injectable({ providedIn: 'root' })
export class CarService {
  private readonly carsSignal = signal<Car[]>(initialCars);
  private readonly authService = inject(AuthService);

  readonly cars = this.carsSignal.asReadonly();
  readonly owners = computed(() => this.authService.users().filter((user) => user.roles.length > 0));
  readonly dashboardSummary = computed(() => this.buildSummary(this.carsSignal()));

  searchCars(query: CarSearchQuery) {
    return of(this.carsSignal()).pipe(
      delay(180),
      map((cars) => this.filterSortAndPage(cars, query))
    );
  }

  getCarById(id: string): Car | undefined {
    return this.carsSignal().find((car) => car.id === id);
  }

  getUserName(userId: string): string {
    return this.authService.users().find((user) => user.id === userId)?.name ?? userId;
  }

  createDraftCar(input: Omit<Car, 'id' | 'createdAt' | 'status' | 'attachments' | 'history'>): Car {
    const nextId = `CAR-${1000 + this.carsSignal().length + 1}`;
    const newCar: Car = {
      ...input,
      id: nextId,
      createdAt: new Date().toISOString().slice(0, 10),
      status: 'Draft',
      attachments: [],
      history: [
        this.createHistoryEntry(this.getUserName(input.initiatorId), 'Draft created through the fast intake form.')
      ]
    };

    this.carsSignal.update((cars) => [newCar, ...cars]);
    return newCar;
  }

  updateCarFields(
    id: string,
    changes: Partial<Pick<Car, 'rootCause' | 'correctiveAction' | 'validationPlan' | 'closureNotes'>>,
    actorName: string
  ): Car | undefined {
    let updatedCar: Car | undefined;

    this.carsSignal.update((cars) =>
      cars.map((car) => {
        if (car.id !== id) {
          return car;
        }

        updatedCar = {
          ...car,
          ...changes,
          history: [this.createHistoryEntry(actorName, 'Workflow notes updated.'), ...car.history]
        };

        return updatedCar;
      })
    );

    return updatedCar;
  }

  addAttachment(id: string, attachment: Attachment, actorName: string): Car | undefined {
    let updatedCar: Car | undefined;

    this.carsSignal.update((cars) =>
      cars.map((car) => {
        if (car.id !== id) {
          return car;
        }

        updatedCar = {
          ...car,
          attachments: [attachment, ...car.attachments],
          history: [this.createHistoryEntry(actorName, `Attachment added: ${attachment.fileName}.`), ...car.history]
        };

        return updatedCar;
      })
    );

    return updatedCar;
  }

  removeAttachment(id: string, attachmentId: string, actorName: string): Car | undefined {
    let updatedCar: Car | undefined;

    this.carsSignal.update((cars) =>
      cars.map((car) => {
        if (car.id !== id) {
          return car;
        }

        const attachment = car.attachments.find((entry) => entry.id === attachmentId);
        updatedCar = {
          ...car,
          attachments: car.attachments.filter((entry) => entry.id !== attachmentId),
          history: attachment
            ? [this.createHistoryEntry(actorName, `Attachment removed: ${attachment.fileName}.`), ...car.history]
            : car.history
        };

        return updatedCar;
      })
    );

    return updatedCar;
  }

  applyTransition(id: string, user: User, targetStatus: CarStatus, comment?: string): Car | undefined {
    let updatedCar: Car | undefined;

    this.carsSignal.update((cars) =>
      cars.map((car) => {
        if (car.id !== id) {
          return car;
        }

        const message = comment ? `Moved to ${targetStatus}. Comment: ${comment}` : `Moved to ${targetStatus}.`;

        updatedCar = {
          ...car,
          status: targetStatus,
          history: [this.createHistoryEntry(user.name, message), ...car.history]
        };

        return updatedCar;
      })
    );

    return updatedCar;
  }

  getAllowedTransitions(car: Car, user: User | null): TransitionDefinition[] {
    if (!user || terminalStatuses.includes(car.status)) {
      return [];
    }

    const transitionMap: Record<CarStatus, TransitionDefinition[]> = {
      Draft: [{ label: 'Submit CAR', targetStatus: 'Open', roles: ['CarInitiator'] }],
      Open: [{ label: 'Start root cause', targetStatus: 'Root Cause', roles: ['CarOwner', 'QualityEngineer'] }],
      'Root Cause': [
        {
          label: 'Advance to corrective action',
          targetStatus: 'Corrective Action',
          roles: ['CarOwner', 'QualityEngineer']
        },
        { label: 'Reject to open', targetStatus: 'Open', roles: ['Approver', 'QualityEngineer'], requiresComment: true }
      ],
      'Corrective Action': [
        { label: 'Send to validation', targetStatus: 'Validation', roles: ['QualityEngineer', 'CarOwner'] },
        { label: 'Reject to root cause', targetStatus: 'Root Cause', roles: ['Approver'], requiresComment: true }
      ],
      Validation: [
        { label: 'Close CAR', targetStatus: 'Closed', roles: ['Approver'] },
        { label: 'Reject to corrective action', targetStatus: 'Corrective Action', roles: ['Approver'], requiresComment: true }
      ],
      Closed: [],
      Cancelled: []
    };

    const commonTransitions: TransitionDefinition[] = [
      { label: 'Cancel CAR', targetStatus: 'Cancelled', roles: ['Approver', 'CarInitiator'], requiresComment: true }
    ];

    return [...transitionMap[car.status], ...commonTransitions].filter((transition) =>
      transition.roles.some((role) => user.roles.includes(role))
    );
  }

  isOverdue(car: Car): boolean {
    return !terminalStatuses.includes(car.status) && car.dueDate < new Date().toISOString().slice(0, 10);
  }

  private filterSortAndPage(cars: Car[], query: CarSearchQuery): CarSearchResult {
    const filteredCars = cars
      .filter((car) => (query.status === 'All' ? true : car.status === query.status))
      .filter((car) => (query.severity === 'All' ? true : car.severity === query.severity))
      .filter((car) => (query.plant === 'All' ? true : car.plant === query.plant))
      .filter((car) => (query.ownerId === 'All' ? true : car.assignedOwnerId === query.ownerId))
      .filter((car) => (query.overdueOnly ? this.isOverdue(car) : true));

    const sortedCars = [...filteredCars].sort((left, right) => {
      const comparison = left[query.sortBy].localeCompare(right[query.sortBy]);
      return query.sortDirection === 'asc' ? comparison : -comparison;
    });

    const startIndex = (query.page - 1) * query.pageSize;
    const items = sortedCars.slice(startIndex, startIndex + query.pageSize);
    const availablePlants = [...new Set(this.carsSignal().map((car) => car.plant))].sort();

    return {
      items,
      total: filteredCars.length,
      availablePlants,
      owners: this.owners()
    };
  }

  private buildSummary(cars: Car[]): DashboardSummary {
    const summary = {
      statusCounts: { ...emptyDashboardSummary.statusCounts },
      severityCounts: { ...emptyDashboardSummary.severityCounts },
      overdueCount: 0,
      total: 0
    } satisfies DashboardSummary;

    return cars.reduce<DashboardSummary>((state, car) => {
      state.statusCounts[car.status] += 1;
      state.severityCounts[car.severity] += 1;
      state.total += 1;
      state.overdueCount += this.isOverdue(car) ? 1 : 0;
      return state;
    }, summary);
  }

  private createHistoryEntry(actor: string, message: string): HistoryEntry {
    return {
      id: `hist-${globalThis.crypto.randomUUID()}`,
      timestamp: new Date().toISOString(),
      actor,
      message
    };
  }
}
