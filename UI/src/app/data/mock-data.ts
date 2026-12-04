import { Car, DashboardSummary, User } from '../models';

export const demoUsers: User[] = [
  {
    id: 'u-initiator',
    name: 'Ava Initiator',
    email: 'ava@example.com',
    password: 'Password1!',
    roles: ['CarInitiator'],
    plant: 'Plant A'
  },
  {
    id: 'u-owner',
    name: 'Owen Owner',
    email: 'owen@example.com',
    password: 'Password1!',
    roles: ['CarOwner'],
    plant: 'Plant B'
  },
  {
    id: 'u-quality',
    name: 'Quinn Quality',
    email: 'quinn@example.com',
    password: 'Password1!',
    roles: ['QualityEngineer'],
    plant: 'Plant A'
  },
  {
    id: 'u-approver',
    name: 'Aria Approver',
    email: 'aria@example.com',
    password: 'Password1!',
    roles: ['Approver'],
    plant: 'Plant C'
  },
  {
    id: 'u-roleless',
    name: 'Riley Readonly',
    email: 'riley@example.com',
    password: 'Password1!',
    roles: [],
    plant: 'Plant A'
  }
];

export const initialCars: Car[] = [
  {
    id: 'CAR-1001',
    title: 'Brake pad wear spike on line 2',
    description: 'Unexpected increase in brake pad wear detected during final inspection.',
    source: 'Audit',
    severity: 'High',
    plant: 'Plant A',
    line: 'Line 2',
    partNumber: 'BP-4490',
    status: 'Open',
    createdAt: '2026-11-28',
    dueDate: '2026-12-03',
    assignedOwnerId: 'u-owner',
    initiatorId: 'u-initiator',
    rootCause: '',
    correctiveAction: '',
    validationPlan: '',
    closureNotes: '',
    attachments: [
      {
        id: 'att-1',
        fileName: 'inspection-photos.zip',
        sizeMb: 18.2,
        uploadedAt: '2026-11-28T08:15:00Z',
        uploadedBy: 'Ava Initiator'
      }
    ],
    history: [
      {
        id: 'hist-1',
        timestamp: '2026-11-28T08:00:00Z',
        actor: 'Ava Initiator',
        message: 'CAR created from audit finding.'
      },
      {
        id: 'hist-2',
        timestamp: '2026-11-29T09:30:00Z',
        actor: 'Owen Owner',
        message: 'Ownership accepted and due date confirmed.'
      }
    ]
  },
  {
    id: 'CAR-1002',
    title: 'Paint adhesion issue on hood assembly',
    description: 'Adhesion test failures observed after curing in three consecutive lots.',
    source: 'Customer complaint',
    severity: 'Critical',
    plant: 'Plant B',
    line: 'Line 5',
    partNumber: 'HD-9920',
    status: 'Root Cause',
    createdAt: '2026-11-20',
    dueDate: '2026-12-07',
    assignedOwnerId: 'u-owner',
    initiatorId: 'u-initiator',
    rootCause: 'Bake cycle drift caused under-cured primer on the hood assembly line.',
    correctiveAction: '',
    validationPlan: '',
    closureNotes: '',
    attachments: [],
    history: [
      {
        id: 'hist-3',
        timestamp: '2026-11-20T11:00:00Z',
        actor: 'Ava Initiator',
        message: 'CAR opened for customer complaint escalation.'
      },
      {
        id: 'hist-4',
        timestamp: '2026-11-25T10:00:00Z',
        actor: 'Owen Owner',
        message: 'Transitioned to Root Cause analysis.'
      }
    ]
  },
  {
    id: 'CAR-1003',
    title: 'Torque drift on suspension fasteners',
    description: 'Torque readings show a trend outside the upper control limit.',
    source: 'SPC alert',
    severity: 'Medium',
    plant: 'Plant C',
    line: 'Line 1',
    partNumber: 'SF-3310',
    status: 'Corrective Action',
    createdAt: '2026-11-18',
    dueDate: '2026-12-12',
    assignedOwnerId: 'u-quality',
    initiatorId: 'u-initiator',
    rootCause: 'Torque tool calibration interval exceeded by 4 days.',
    correctiveAction: 'Recalibrate tooling, retrain operators, and lock station when calibration expires.',
    validationPlan: '',
    closureNotes: '',
    attachments: [],
    history: [
      {
        id: 'hist-5',
        timestamp: '2026-11-18T07:45:00Z',
        actor: 'Ava Initiator',
        message: 'SPC alert converted to CAR.'
      }
    ]
  },
  {
    id: 'CAR-1004',
    title: 'Door harness clip misalignment',
    description: 'Clip alignment issue found during layered process audit.',
    source: 'Layered audit',
    severity: 'Low',
    plant: 'Plant A',
    line: 'Line 4',
    partNumber: 'DH-2201',
    status: 'Validation',
    createdAt: '2026-11-10',
    dueDate: '2026-12-05',
    assignedOwnerId: 'u-quality',
    initiatorId: 'u-initiator',
    rootCause: 'Fixture wear introduced 3 mm positional drift.',
    correctiveAction: 'Replace fixture stop, add weekly wear verification, and update PM checklist.',
    validationPlan: 'Run 3 shifts of layered audit checks with 100% conformance target.',
    closureNotes: '',
    attachments: [],
    history: [
      {
        id: 'hist-6',
        timestamp: '2026-11-10T12:00:00Z',
        actor: 'Quinn Quality',
        message: 'Validation monitoring plan started.'
      }
    ]
  },
  {
    id: 'CAR-1005',
    title: 'Seat rail cosmetic scratch trend',
    description: 'Recurring superficial scratches on inbound seat rail assemblies.',
    source: 'Supplier containment',
    severity: 'Medium',
    plant: 'Plant B',
    line: 'Line 6',
    partNumber: 'SR-7840',
    status: 'Closed',
    createdAt: '2026-10-22',
    dueDate: '2026-11-15',
    assignedOwnerId: 'u-owner',
    initiatorId: 'u-initiator',
    rootCause: 'Packaging divider height insufficient for mixed pallet loads.',
    correctiveAction: 'Supplier updated packaging dunnage and receiving check sheet.',
    validationPlan: 'Verify three incoming shipments show zero damage.',
    closureNotes: 'Closed after three clean lots and customer acknowledgement.',
    attachments: [],
    history: [
      {
        id: 'hist-7',
        timestamp: '2026-11-16T09:00:00Z',
        actor: 'Aria Approver',
        message: 'CAR closed after successful validation.'
      }
    ]
  }
];

export const emptyDashboardSummary: DashboardSummary = {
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
