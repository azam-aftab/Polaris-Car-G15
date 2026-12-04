export type UserRole = 'CarInitiator' | 'CarOwner' | 'QualityEngineer' | 'Approver';

export type CarStatus =
  | 'Draft'
  | 'Open'
  | 'Root Cause'
  | 'Corrective Action'
  | 'Validation'
  | 'Closed'
  | 'Cancelled';

export type Severity = 'Low' | 'Medium' | 'High' | 'Critical';

export interface User {
  id: string;
  name: string;
  email: string;
  password?: string;
  roles: UserRole[];
  plant: string;
}

export interface SignUpRequest {
  name: string;
  email: string;
  password: string;
  role: UserRole;
  plant: string;
}

export interface Attachment {
  id: string;
  fileName: string;
  sizeMb: number;
  uploadedAt: string;
  uploadedBy: string;
}

export interface HistoryEntry {
  id: string;
  timestamp: string;
  actor: string;
  message: string;
}

export interface Car {
  id: string;
  title: string;
  description: string;
  source: string;
  severity: Severity;
  plant: string;
  line: string;
  partNumber: string;
  status: CarStatus;
  createdAt: string;
  dueDate: string;
  assignedOwnerId: string;
  initiatorId: string;
  rootCause: string;
  correctiveAction: string;
  validationPlan: string;
  closureNotes: string;
  attachments: Attachment[];
  history: HistoryEntry[];
}

export interface CarSearchQuery {
  status: CarStatus | 'All';
  severity: Severity | 'All';
  plant: string | 'All';
  ownerId: string | 'All';
  overdueOnly: boolean;
  sortBy: 'dueDate' | 'createdAt';
  sortDirection: 'asc' | 'desc';
  page: number;
  pageSize: number;
}

export interface CarSearchResult {
  items: Car[];
  total: number;
  availablePlants: string[];
  owners: User[];
}

export interface DashboardSummary {
  statusCounts: Record<CarStatus, number>;
  severityCounts: Record<Severity, number>;
  overdueCount: number;
  total: number;
}

export interface TransitionDefinition {
  label: string;
  targetStatus: CarStatus;
  roles: UserRole[];
  requiresComment?: boolean;
}
