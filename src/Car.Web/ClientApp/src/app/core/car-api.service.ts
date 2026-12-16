import { HttpClient, HttpEvent, HttpParams, HttpRequest } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AvailableTransition,
  CarAssignee,
  CarAttachment,
  CarDetails,
  CarSeverity,
  CarSource,
  CarStatus,
  CarSummary,
  CreateCarRequest,
  PagedCars,
  UpdateCarRequest,
} from './models';

export interface CarFilters {
  status?: CarStatus;
  severity?: CarSeverity;
  plant?: string;
  ownerId?: string;
  overdue?: boolean;
  search?: string;
  sortBy: 'createdAt' | 'dueDate';
  sortDirection: 'asc' | 'desc';
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class CarApiService {
  constructor(private readonly http: HttpClient) {}

  getSummary(): Observable<CarSummary> {
    return this.http.get<CarSummary>('/api/v1/cars/summary');
  }

  getCars(filters: CarFilters): Observable<PagedCars> {
    let params = new HttpParams()
      .set('page', filters.page)
      .set('pageSize', filters.pageSize)
      .set('sortBy', filters.sortBy)
      .set('sortDirection', filters.sortDirection);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.severity) params = params.set('severity', filters.severity);
    if (filters.plant) params = params.set('plant', filters.plant);
    if (filters.ownerId) params = params.set('ownerId', filters.ownerId);
    if (filters.overdue !== undefined) params = params.set('overdue', filters.overdue);
    if (filters.search) params = params.set('search', filters.search);
    return this.http.get<PagedCars>('/api/v1/cars', { params });
  }

  getCar(id: string): Observable<CarDetails> {
    return this.http.get<CarDetails>(`/api/v1/cars/${id}`);
  }

  createCar(request: CreateCarRequest): Observable<CarDetails> {
    return this.http.post<CarDetails>('/api/v1/cars', request, {
      headers: { 'Idempotency-Key': crypto.randomUUID() },
    });
  }

  updateCar(id: string, request: UpdateCarRequest): Observable<CarDetails> {
    return this.http.put<CarDetails>(`/api/v1/cars/${id}`, request);
  }

  getTransitions(id: string): Observable<AvailableTransition[]> {
    return this.http.get<AvailableTransition[]>(`/api/v1/cars/${id}/transitions`);
  }

  transition(id: string, toStatus: CarStatus, comment: string | null): Observable<CarDetails> {
    return this.http.post<CarDetails>(`/api/v1/cars/${id}/transitions`, { toStatus, comment });
  }

  getAssignees(role: 'Car.Owner' | 'Car.Approver'): Observable<CarAssignee[]> {
    return this.http.get<CarAssignee[]>('/api/v1/users/assignees', {
      params: { role },
    });
  }

  getAttachments(id: string): Observable<CarAttachment[]> {
    return this.http.get<CarAttachment[]>(`/api/v1/cars/${id}/attachments`);
  }

  uploadAttachments(id: string, files: FileList): Observable<HttpEvent<CarAttachment[]>> {
    const body = new FormData();
    Array.from(files).forEach((file) => body.append('files', file, file.name));
    const request = new HttpRequest<FormData>(
      'POST',
      `/api/v1/cars/${id}/attachments`,
      body,
      { reportProgress: true },
    );
    return this.http.request<CarAttachment[]>(request);
  }

  downloadAttachment(carId: string, attachmentId: string): Observable<Blob> {
    return this.http.get(`/api/v1/cars/${carId}/attachments/${attachmentId}`, {
      responseType: 'blob',
    });
  }

  removeAttachment(carId: string, attachmentId: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/cars/${carId}/attachments/${attachmentId}`);
  }

  get statusValues(): CarStatus[] {
    return [
      'Draft',
      'Open',
      'Containment',
      'RootCauseAnalysis',
      'CorrectiveAction',
      'Verification',
      'Closed',
      'Cancelled',
    ];
  }

  get severityValues(): CarSeverity[] {
    return ['Low', 'Medium', 'High', 'Critical'];
  }

  get sourceValues(): CarSource[] {
    return ['InternalAudit', 'CustomerComplaint', 'ProductionNonconformance', 'Supplier'];
  }
}
