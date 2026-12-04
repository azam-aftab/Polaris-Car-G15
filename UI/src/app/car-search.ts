import { Params } from '@angular/router';
import { CarSearchQuery, CarStatus, Severity } from './models';

export const statusOptions: Array<CarStatus | 'All'> = [
  'All',
  'Draft',
  'Open',
  'Root Cause',
  'Corrective Action',
  'Validation',
  'Closed',
  'Cancelled'
];

export const severityOptions: Array<Severity | 'All'> = ['All', 'Low', 'Medium', 'High', 'Critical'];

export const defaultCarSearchQuery: CarSearchQuery = {
  status: 'All',
  severity: 'All',
  plant: 'All',
  ownerId: 'All',
  overdueOnly: false,
  sortBy: 'dueDate',
  sortDirection: 'asc',
  page: 1,
  pageSize: 5
};

export function buildCarQueryParams(query: CarSearchQuery): Params {
  return {
    status: query.status,
    severity: query.severity,
    plant: query.plant,
    ownerId: query.ownerId,
    overdueOnly: String(query.overdueOnly),
    sortBy: query.sortBy,
    sortDirection: query.sortDirection,
    page: query.page,
    pageSize: query.pageSize
  };
}

export function parseCarQueryParams(params: Record<string, unknown>): CarSearchQuery {
  const status = readStatus(params['status']);
  const severity = readSeverity(params['severity']);
  const sortBy = params['sortBy'] === 'createdAt' ? 'createdAt' : 'dueDate';
  const sortDirection = params['sortDirection'] === 'desc' ? 'desc' : 'asc';
  const page = readNumber(params['page'], defaultCarSearchQuery.page);
  const pageSize = readPageSize(params['pageSize']);

  return {
    status,
    severity,
    plant: readText(params['plant']) || 'All',
    ownerId: readText(params['ownerId']) || 'All',
    overdueOnly: String(params['overdueOnly']) === 'true',
    sortBy,
    sortDirection,
    page,
    pageSize
  };
}

function readStatus(value: unknown): CarStatus | 'All' {
  return statusOptions.includes(value as CarStatus | 'All')
    ? (value as CarStatus | 'All')
    : defaultCarSearchQuery.status;
}

function readSeverity(value: unknown): Severity | 'All' {
  return severityOptions.includes(value as Severity | 'All')
    ? (value as Severity | 'All')
    : defaultCarSearchQuery.severity;
}

function readText(value: unknown): string {
  return typeof value === 'string' && value.trim().length > 0 ? value : '';
}

function readNumber(value: unknown, fallback: number): number {
  const parsed = Number(value);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : fallback;
}

function readPageSize(value: unknown): number {
  const parsed = readNumber(value, defaultCarSearchQuery.pageSize);
  return [5, 10, 20].includes(parsed) ? parsed : defaultCarSearchQuery.pageSize;
}
