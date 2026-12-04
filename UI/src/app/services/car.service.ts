import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, map, tap } from 'rxjs';
import {
  AddAttachmentApiRequest,
  ApiAttachment,
  ApiCar,
  ApiCarSearchResponse,
  ApiDashboardSummaryResponse,
  ApiHistoryEntry,
  ApiUser,
  CarTransitionApiRequest,
  CreateCarApiRequest,
  UpdateCarNotesApiRequest
} from '../api.models';
import { apiConfig } from '../api.config';
import {
  Attachment,
  Car,
  CarSearchQuery,
  CarSearchResult,
  CarStatus,
  DashboardSummary,
  HistoryEntry,
  TransitionDefinition,
  User,
  UserRole
} from '../models';

const terminalStatuses: CarStatus[] = ['Closed', 'Cancelled'];
const emptyDashboardSummary: DashboardSummary = {
  statusCounts: {
    Draft: 0,
    Open: 0,
    'Root Cause': 0,
    'Corrective Action': 0,
    Validation: 0,
    Closed: 0,
    Cancelled: 0
  },
  severityCounts: {
    Low: 0,
    Medium: 0,
    High: 0,
    Critical: 0
  },
  overdueCount: 0,
  total: 0
};

@Injectable({ providedIn: 'root' })
export class CarService {
  private readonly http = inject(HttpClient);
  private readonly usersSignal = signal<User[]>([]);
  private readonly availablePlantsSignal = signal<string[]>([]);
  private readonly dashboardSummarySignal = signal<DashboardSummary>(this.cloneDashboardSummary());

  readonly owners = computed(() => this.usersSignal().filter((user) => user.roles.length > 0));
  readonly availablePlants = this.availablePlantsSignal.asReadonly();
  readonly dashboardSummary = this.dashboardSummarySignal.asReadonly();

  searchCars(query: CarSearchQuery): Observable<CarSearchResult> {
    return this.http
      .get<ApiCarSearchResponse>(`${apiConfig.baseUrl}/api/v1/cars`, {
        params: this.buildSearchParams(query)
      })
      .pipe(
        map((response) => ({
          items: response.items.map((item) => this.mapApiCar(item)),
          total: response.total,
          availablePlants: [...response.availablePlants].sort((left, right) => left.localeCompare(right)),
          owners: response.owners.map((owner) => this.mapApiUser(owner)).filter((owner) => owner.roles.length > 0)
        })),
        tap((result) => {
          this.availablePlantsSignal.set(result.availablePlants);
          this.syncUsers(result.owners);
        })
      );
  }

  getCarById(id: string): Observable<Car> {
    return this.http.get<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars/${encodeURIComponent(id)}`).pipe(map((car) => this.mapApiCar(car)));
  }

  loadOwners(): Observable<User[]> {
    return this.http.get<ApiUser[]>(`${apiConfig.baseUrl}/api/v1/users`).pipe(
      map((users) => users.map((user) => this.mapApiUser(user)).filter((user) => user.roles.length > 0)),
      tap((users) => this.syncUsers(users))
    );
  }

  createDraftCar(request: CreateCarApiRequest): Observable<Car> {
    return this.http.post<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars`, request).pipe(map((car) => this.mapApiCar(car)));
  }

  updateCarFields(
    id: string,
    changes: Pick<Car, 'rootCause' | 'correctiveAction' | 'validationPlan' | 'closureNotes'>
  ): Observable<Car> {
    const request: UpdateCarNotesApiRequest = {
      rootCause: changes.rootCause,
      correctiveAction: changes.correctiveAction,
      validationPlan: changes.validationPlan,
      closureNotes: changes.closureNotes
    };

    return this.http.put<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars/${encodeURIComponent(id)}/notes`, request).pipe(map((car) => this.mapApiCar(car)));
  }

  applyTransition(id: string, targetStatus: CarStatus, comment?: string): Observable<Car> {
    const request: CarTransitionApiRequest = {
      targetStatus,
      comment: comment?.trim() ? comment.trim() : undefined
    };

    return this.http
      .post<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars/${encodeURIComponent(id)}/transitions`, request)
      .pipe(map((car) => this.mapApiCar(car)));
  }

  addAttachment(id: string, fileName: string): Observable<Car> {
    const request: AddAttachmentApiRequest = { fileName };
    return this.http
      .post<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars/${encodeURIComponent(id)}/attachments`, request)
      .pipe(map((car) => this.mapApiCar(car)));
  }

  removeAttachment(id: string, attachmentId: string): Observable<Car> {
    return this.http
      .delete<ApiCar>(`${apiConfig.baseUrl}/api/v1/cars/${encodeURIComponent(id)}/attachments/${encodeURIComponent(attachmentId)}`)
      .pipe(map((car) => this.mapApiCar(car)));
  }

  loadDashboardSummary(): Observable<DashboardSummary> {
    return this.http.get<ApiDashboardSummaryResponse>(`${apiConfig.baseUrl}/api/v1/dashboard/summary`).pipe(
      map((response) => this.mapDashboardSummary(response)),
      tap((summary) => this.dashboardSummarySignal.set(summary))
    );
  }

  getUserName(userId: string): string {
    return this.usersSignal().find((user) => user.id === userId)?.name ?? userId;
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

  private buildSearchParams(query: CarSearchQuery): HttpParams {
    return new HttpParams()
      .set('status', query.status)
      .set('severity', query.severity)
      .set('plant', query.plant)
      .set('ownerId', query.ownerId)
      .set('overdueOnly', String(query.overdueOnly))
      .set('sortBy', query.sortBy)
      .set('sortDirection', query.sortDirection)
      .set('page', String(query.page))
      .set('pageSize', String(query.pageSize));
  }

  private mapApiCar(car: ApiCar): Car {
    return {
      id: car.id,
      title: car.title,
      description: car.description,
      source: car.source,
      severity: this.toSeverity(car.severity),
      plant: car.plant,
      line: car.line,
      partNumber: car.partNumber,
      status: this.toStatus(car.status),
      createdAt: car.createdAt,
      dueDate: car.dueDate,
      assignedOwnerId: car.assignedOwnerId,
      initiatorId: car.initiatorId,
      rootCause: car.rootCause,
      correctiveAction: car.correctiveAction,
      validationPlan: car.validationPlan,
      closureNotes: car.closureNotes,
      attachments: car.attachments.map((attachment) => this.mapAttachment(attachment)),
      history: car.history.map((entry) => this.mapHistoryEntry(entry))
    };
  }

  private mapAttachment(attachment: ApiAttachment): Attachment {
    return {
      id: attachment.id,
      fileName: attachment.fileName,
      sizeMb: attachment.sizeMb,
      uploadedAt: attachment.uploadedAt,
      uploadedBy: attachment.uploadedBy
    };
  }

  private mapHistoryEntry(entry: ApiHistoryEntry): HistoryEntry {
    return {
      id: entry.id,
      timestamp: entry.timestamp,
      actor: entry.actor,
      message: entry.message
    };
  }

  private mapApiUser(user: ApiUser): User {
    return {
      id: user.id,
      name: user.name,
      email: user.email,
      plant: user.plant,
      roles: user.roles.filter((role): role is UserRole => this.isUserRole(role))
    };
  }

  private mapDashboardSummary(response: ApiDashboardSummaryResponse): DashboardSummary {
    const summary = this.cloneDashboardSummary();
    summary.severityCounts.Low = Number(response.severityCounts['Low'] ?? 0);
    summary.severityCounts.Medium = Number(response.severityCounts['Medium'] ?? 0);
    summary.severityCounts.High = Number(response.severityCounts['High'] ?? 0);
    summary.severityCounts.Critical = Number(response.severityCounts['Critical'] ?? 0);
    summary.overdueCount = response.overdueCount;
    summary.total = response.total;
    return summary;
  }

  private syncUsers(users: User[]): void {
    this.usersSignal.update((existingUsers) => {
      const mergedUsers = new Map(existingUsers.map((user) => [user.id, user]));
      users.forEach((user) => mergedUsers.set(user.id, user));
      return [...mergedUsers.values()].sort((left, right) => left.name.localeCompare(right.name));
    });
  }

  private toStatus(value: string): CarStatus {
    switch (value) {
      case 'Draft':
      case 'Open':
      case 'Root Cause':
      case 'Corrective Action':
      case 'Validation':
      case 'Closed':
      case 'Cancelled':
        return value;
      default:
        console.error(`Unexpected CAR status received from API: ${value}`);
        return 'Draft';
    }
  }

  private toSeverity(value: string): Car['severity'] {
    switch (value) {
      case 'Low':
      case 'Medium':
      case 'High':
      case 'Critical':
        return value;
      default:
        console.error(`Unexpected CAR severity received from API: ${value}`);
        return 'Medium';
    }
  }

  private isUserRole(value: unknown): value is UserRole {
    return value === 'CarInitiator' || value === 'CarOwner' || value === 'QualityEngineer' || value === 'Approver';
  }

  private cloneDashboardSummary(): DashboardSummary {
    return {
      statusCounts: { ...emptyDashboardSummary.statusCounts },
      severityCounts: { ...emptyDashboardSummary.severityCounts },
      overdueCount: 0,
      total: 0
    };
  }
}
