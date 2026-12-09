export type CarStatus =
  | 'Draft'
  | 'Open'
  | 'Containment'
  | 'RootCauseAnalysis'
  | 'CorrectiveAction'
  | 'Verification'
  | 'Closed'
  | 'Cancelled';

export type CarSeverity = 'Low' | 'Medium' | 'High' | 'Critical';
export type CarSource = 'InternalAudit' | 'CustomerComplaint' | 'ProductionNonconformance' | 'Supplier';

export interface LoginResponse {
  accessToken: string;
  tokenType: string;
  expiresAt: string;
}

export interface MeResponse {
  id: string;
  userName: string;
  displayName: string;
  roles: string[];
}

export interface CarSummary {
  byStatus: Record<CarStatus, number>;
  bySeverity: Record<CarSeverity, number>;
  overdueCount: number;
}

export interface CarListItem {
  id: string;
  number: string;
  title: string | null;
  severity: CarSeverity;
  status: CarStatus;
  plant: string | null;
  ownerId: string | null;
  dueDate: string | null;
  createdAt: string;
}

export interface PagedCars {
  items: CarListItem[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CarHistory {
  timestamp: string;
  userId: string;
  action: string;
  fromStatus: CarStatus | null;
  toStatus: CarStatus | null;
  field: string | null;
  oldValue: string | null;
  newValue: string | null;
  comment: string | null;
}

export interface CarDetails {
  id: string;
  number: string;
  title: string | null;
  description: string | null;
  source: CarSource;
  severity: CarSeverity;
  plant: string | null;
  line: string | null;
  partNumber: string | null;
  initiatorId: string | null;
  ownerId: string | null;
  approverId: string | null;
  dueDate: string | null;
  containmentAction: string | null;
  rootCause: string | null;
  correctiveActionPlan: string | null;
  verificationNotes: string | null;
  status: CarStatus;
  createdAt: string;
  closedAt: string | null;
  cancellationComment: string | null;
  rowVersion: string;
  history: CarHistory[];
}

export interface CarAttachment {
  id: string;
  fileName: string;
  sizeBytes: number;
  contentType: string;
  uploadedBy: string;
  uploadedAt: string;
}

export interface CarAssignee {
  id: string;
  userName: string;
  displayName: string;
}

export interface AvailableTransition {
  toStatus: CarStatus;
  requiresComment: boolean;
}

export interface CreateCarRequest {
  title: string;
  description: string;
  source: CarSource;
  severity: CarSeverity;
  plant: string;
  line: string | null;
  partNumber: string | null;
}

export interface UpdateCarRequest extends CreateCarRequest {
  rowVersion: string;
  ownerId: string | null;
  approverId: string | null;
  dueDate: string | null;
  containmentAction: string | null;
  rootCause: string | null;
  correctiveActionPlan: string | null;
  verificationNotes: string | null;
}
