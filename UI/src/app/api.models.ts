import { Severity, UserRole } from './models';

export interface ApiUser {
  id: string;
  name: string;
  email: string;
  plant: string;
  roles: string[];
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface SignUpApiRequest {
  name: string;
  email: string;
  password: string;
  role: UserRole;
  plant: string;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: ApiUser;
}

export interface ApiAttachment {
  id: string;
  fileName: string;
  sizeMb: number;
  uploadedAt: string;
  uploadedBy: string;
}

export interface ApiHistoryEntry {
  id: string;
  timestamp: string;
  actor: string;
  message: string;
}

export interface ApiCar {
  id: string;
  title: string;
  description: string;
  source: string;
  severity: Severity | string;
  plant: string;
  line: string;
  partNumber: string;
  status: string;
  createdAt: string;
  dueDate: string;
  assignedOwnerId: string;
  initiatorId: string;
  rootCause: string;
  correctiveAction: string;
  validationPlan: string;
  closureNotes: string;
  attachments: ApiAttachment[];
  history: ApiHistoryEntry[];
}

export interface ApiCarSearchResponse {
  items: ApiCar[];
  total: number;
  availablePlants: string[];
  owners: ApiUser[];
}

export interface ApiDashboardSummaryResponse {
  statusCounts: Record<string, number>;
  severityCounts: Record<string, number>;
  overdueCount: number;
  total: number;
}

export interface CreateCarApiRequest {
  title: string;
  description: string;
  source: string;
  severity: Severity;
  plant: string;
  line: string;
  partNumber: string;
  dueDate: string;
  assignedOwnerId: string;
  initiatorId: string;
  rootCause: string;
  correctiveAction: string;
  validationPlan: string;
  closureNotes: string;
}

export interface UpdateCarNotesApiRequest {
  rootCause: string;
  correctiveAction: string;
  validationPlan: string;
  closureNotes: string;
}

export interface CarTransitionApiRequest {
  targetStatus: string;
  comment?: string;
}

export interface AddAttachmentApiRequest {
  fileName: string;
}
