import { DatePipe } from '@angular/common';
import { HttpEventType } from '@angular/common/http';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthStore } from '../core/auth.store';
import { CarApiService } from '../core/car-api.service';
import { ConflictStore } from '../core/conflict.store';
import {
  AvailableTransition,
  CarAssignee,
  CarAttachment,
  CarDetails,
  CarSeverity,
  CarSource,
  CarStatus,
  UpdateCarRequest,
} from '../core/models';
import { StatusBadgeComponent } from '../shared/status-badge.component';

@Component({
  standalone: true,
  imports: [DatePipe, ReactiveFormsModule, RouterLink, StatusBadgeComponent],
  template: `
    @if (car(); as current) {
      <p class="eyebrow"><a routerLink="/cars">CAR List</a> / {{ current.number }}</p>
      <section class="page-heading detail-heading">
        <div>
          <h1>{{ current.number }} · {{ current.title || 'Untitled' }}</h1>
          <div class="badges">
            <app-status-badge [value]="current.status" />
            <app-status-badge [value]="current.severity" kind="severity" />
          </div>
        </div>
        <a class="secondary-button link-button" routerLink="/cars">Back to list</a>
      </section>

      @if (error()) { <p class="error-message" role="alert">{{ error() }}</p> }
      @if (notice()) { <p class="success-message" role="status">{{ notice() }}</p> }

      <section class="panel" aria-labelledby="details-heading">
        <h2 id="details-heading">CAR details</h2>
        <form [formGroup]="form" (ngSubmit)="save()">
          <div class="form-grid">
            <div class="field">
              <label for="title">Title</label>
              <input id="title" formControlName="title" maxlength="200" />
            </div>
            <div class="field">
              <label for="source">Source</label>
              <select id="source" formControlName="source">
                @for (source of sources; track source) { <option [value]="source">{{ sourceLabel(source) }}</option> }
              </select>
            </div>
            <div class="field">
              <label for="severity">Severity</label>
              <select id="severity" formControlName="severity">
                @for (severity of severities; track severity) { <option [value]="severity">{{ severity }}</option> }
              </select>
            </div>
            <div class="field">
              <label for="plant">Plant</label>              <input id="plant" formControlName="plant" />
            </div>
            <div class="field">
              <label for="line">Production line</label><input id="line" formControlName="line" />
            </div>
            <div class="field">
              <label for="part-number">Part number</label><input id="part-number" formControlName="partNumber" />
            </div>
            <div class="field">
              <label for="owner">Owner</label>
              <select id="owner" formControlName="ownerId">
                <option value="">Select an owner</option>
                @for (person of owners(); track person.id) {
                  <option [value]="person.id">{{ person.displayName }} ({{ person.userName }})</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="approver">Approver</label>
              <select id="approver" formControlName="approverId">
                <option value="">Select an approver</option>
                @for (person of approvers(); track person.id) {
                  <option [value]="person.id">{{ person.displayName }} ({{ person.userName }})</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="due-date">Due date</label>
              <input id="due-date" type="date" formControlName="dueDate" />
            </div>
            <div class="field full-width">
              <label for="description">Description</label>
              <textarea id="description" rows="4" formControlName="description"></textarea>
            </div>
            <div class="field full-width">
              <label for="containment">Containment action</label>
              <textarea id="containment" rows="3" formControlName="containmentAction"></textarea>
            </div>
            <div class="field full-width">
              <label for="root-cause">Root cause</label>
              <textarea id="root-cause" rows="3" formControlName="rootCause"></textarea>
            </div>
            <div class="field full-width">
              <label for="corrective-action">Corrective action plan</label>
              <textarea id="corrective-action" rows="3" formControlName="correctiveActionPlan"></textarea>
            </div>
            <div class="field full-width">
              <label for="verification">Verification notes</label>
              <textarea id="verification" rows="3" formControlName="verificationNotes"></textarea>
            </div>
          </div>
          @if (canSave()) {
            <div class="form-actions">
              <button class="primary-button" type="submit" [disabled]="form.invalid || saving()">
                {{ saving() ? 'Saving…' : 'Save changes' }}
              </button>
            </div>
          }
        </form>
      </section>

      <section class="panel" aria-labelledby="workflow-heading">
        <h2 id="workflow-heading">Workflow actions</h2>
        @if (transitions().length) {
          @if (requiresComment()) {
            <div class="field">
              <label for="transition-comment">Comment for rejection, cancellation, or return</label>
              <textarea id="transition-comment" rows="3" [value]="transitionComment()" (input)="transitionComment.set($any($event.target).value)"></textarea>
            </div>
          }
          <div class="action-list">
            @for (transition of transitions(); track transition.toStatus) {
              <button class="secondary-button" type="button" (click)="runTransition(transition)" [disabled]="transition.requiresComment && !transitionComment().trim()">
                {{ transitionLabel(transition.toStatus) }}
              </button>
            }
          </div>
        } @else {
          <p>No workflow actions are currently available to your account.</p>
        }
      </section>

      <section class="panel" aria-labelledby="attachments-heading">
        <h2 id="attachments-heading">Attachments <span class="subtle">({{ attachments().length }} of 20)</span></h2>
        @if (canUpload()) {
          <div class="field">
            <label for="attachment-files">Add files (JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV; up to 25 MB each)</label>
            <input id="attachment-files" type="file" multiple accept=".jpg,.png,.heic,.pdf,.docx,.xlsx,.pptx,.txt,.csv" (change)="upload($event)" />
          </div>
          @if (uploading()) {
            <label class="progress-label" for="upload-progress">Upload progress: {{ uploadProgress() }}%</label>
            <progress id="upload-progress" max="100" [value]="uploadProgress()">{{ uploadProgress() }}%</progress>
          }
        }
        <ul class="attachment-list">
          @for (attachment of attachments(); track attachment.id) {
            <li>
              <div>
                <strong>{{ attachment.fileName }}</strong>
                <span class="subtle">{{ formatSize(attachment.sizeBytes) }} · Added {{ attachment.uploadedAt | date:'medium' }}</span>
              </div>
              <div class="attachment-actions">
                <button class="secondary-button" type="button" (click)="download(attachment)">Download</button>
                @if (canRemove(attachment)) {
                  <button class="danger-button" type="button" (click)="remove(attachment)">Remove</button>
                }
              </div>
            </li>
          } @empty {
            <li>No attachments have been added.</li>
          }
        </ul>
      </section>

      <section class="panel" aria-labelledby="history-heading">
        <h2 id="history-heading">Audit timeline</h2>
        <ol class="timeline">
          @for (event of current.history; track $index) {
            <li>
              <time [attr.datetime]="event.timestamp">{{ event.timestamp | date:'medium' }}</time>
              <strong>{{ historyTitle(event) }}</strong>
              @if (event.fromStatus || event.toStatus) {
                <p>{{ event.fromStatus || 'Created' }} → {{ event.toStatus || 'Updated' }}</p>
              }
              @if (event.field) {
                <p>{{ event.field }}: <span>{{ event.oldValue || '—' }}</span> → <span>{{ event.newValue || '—' }}</span></p>
              }
              @if (event.comment) { <p>{{ event.comment }}</p> }
              <p class="subtle">By {{ event.userId }}</p>
            </li>
          } @empty {
            <li>No history is available.</li>
          }
        </ol>
      </section>
    } @else if (error()) {
      <p class="error-message" role="alert">{{ error() }}</p>
    } @else {
      <p role="status">Loading CAR…</p>
    }
  `,
  styles: `
    .detail-heading { align-items: flex-start; }
    .detail-heading h1 { margin-bottom: .6rem; }
    .badges, .action-list, .attachment-actions { display: flex; flex-wrap: wrap; gap: .6rem; }
    .attachment-list, .timeline { padding-left: 1.5rem; }
    .attachment-list li { display: flex; justify-content: space-between; align-items: center; gap: 1rem; padding: .8rem 0; border-bottom: 1px solid var(--color-border); }
    .attachment-list li > div:first-child { display: grid; gap: .25rem; }
    .timeline li { border-left: 3px solid var(--color-accent); padding: 0 0 1.2rem 1rem; margin-left: .3rem; }
    .timeline time, .timeline strong { display: block; }
    .timeline time, .subtle { color: var(--color-muted); font-size: .9rem; }
    progress { display: block; width: min(100%, 36rem); height: 1.25rem; }
    .progress-label { display: block; margin: .5rem 0; }
    @media (max-width: 700px) { .attachment-list li { align-items: flex-start; flex-direction: column; } }
  `,
})
export class CarDetailComponent implements OnInit, OnDestroy {
  readonly car = signal<CarDetails | null>(null);
  readonly transitions = signal<AvailableTransition[]>([]);
  readonly attachments = signal<CarAttachment[]>([]);
  readonly owners = signal<CarAssignee[]>([]);
  readonly approvers = signal<CarAssignee[]>([]);
  readonly error = signal<string | null>(null);
  readonly notice = signal<string | null>(null);
  readonly saving = signal(false);
  readonly uploading = signal(false);
  readonly uploadProgress = signal(0);
  readonly transitionComment = signal('');
  readonly sources: CarSource[] = ['InternalAudit', 'CustomerComplaint', 'ProductionNonconformance', 'Supplier'];
  readonly severities: CarSeverity[] = ['Low', 'Medium', 'High', 'Critical'];
  readonly form = inject(FormBuilder).nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.maxLength(4000)]],
    source: ['InternalAudit' as CarSource],
    severity: ['Low' as CarSeverity],
    plant: ['', [Validators.required, Validators.maxLength(200)]],
    line: '',
    partNumber: '',
    ownerId: '',
    approverId: '',
    dueDate: '',
    containmentAction: '',
    rootCause: '',
    correctiveActionPlan: '',
    verificationNotes: '',
  });
  readonly canEditBasics = computed(() => this.canEditDraft());
  private readonly carId: string;
  private readonly reloadLatest = () => this.load();

  constructor(
    private readonly route: ActivatedRoute,
    private readonly api: CarApiService,
    private readonly auth: AuthStore,
    private readonly conflicts: ConflictStore,
  ) {
    this.carId = this.route.snapshot.paramMap.get('id') ?? '';
  }

  ngOnInit(): void {
    this.conflicts.registerReload(this.reloadLatest);
    this.load();
    this.api.getAssignees('Car.Owner').subscribe({ next: (users) => this.owners.set(users) });
    this.api.getAssignees('Car.Approver').subscribe({ next: (users) => this.approvers.set(users) });
  }

  ngOnDestroy(): void {
    this.conflicts.clearReload(this.reloadLatest);
  }

  canEditDraft(): boolean {
    const car = this.car();
    const user = this.auth.currentUser();
    return !!car && !!user && car.status === 'Draft'
      && car.initiatorId === user.id && user.roles.includes('Car.Initiator');
  }

  canEditOwner(): boolean {
    const car = this.car();
    const user = this.auth.currentUser();
    if (!car || !user) return false;
    if (this.canEditDraft()) return true;
    return car.status !== 'Closed' && car.status !== 'Cancelled'
      && car.status !== 'Draft' && user.roles.includes('Car.Approver');
  }

  canEditStage(status: CarStatus): boolean {
    const car = this.car();
    const user = this.auth.currentUser();
    if (!car || !user || car.status !== status) return false;
    return user.roles.includes('Car.Approver')
      || (user.roles.includes('Car.Owner') && car.ownerId === user.id);
  }

  canEditVerification(): boolean {
    return this.car()?.status === 'Verification'
      && this.auth.currentUser()?.roles.includes('Car.Approver') === true;
  }

  canSave(): boolean {
    return this.canEditDraft()
      || this.canEditOwner()
      || this.canEditStage('Containment')
      || this.canEditStage('RootCauseAnalysis')
      || this.canEditStage('CorrectiveAction')
      || this.canEditVerification();
  }

  requiresComment(): boolean {
    return this.transitions().some((transition) => transition.requiresComment);
  }

  canUpload(): boolean {
    const car = this.car();
    const user = this.auth.currentUser();
    if (!car || !user || this.attachments().length >= 20
      || car.status === 'Closed' || car.status === 'Cancelled') return false;
    return user.roles.includes('Car.Approver')
      || (user.roles.includes('Car.Initiator') && car.initiatorId === user.id)
      || (user.roles.includes('Car.Owner') && car.ownerId === user.id);
  }

  canRemove(attachment: CarAttachment): boolean {
    const user = this.auth.currentUser();
    const status = this.car()?.status;
    return !!user && status !== 'Closed' && status !== 'Cancelled'
      && (user.roles.includes('Car.Approver') || attachment.uploadedBy === user.id);
  }

  sourceLabel(source: CarSource): string {
    return source === 'ProductionNonconformance' ? 'Production nonconformance' : source.replace(/([a-z])([A-Z])/g, '$1 $2');
  }

  transitionLabel(status: CarStatus): string {
    if (status === 'RootCauseAnalysis') return 'Move to root cause analysis';
    if (status === 'CorrectiveAction' && this.car()?.status === 'Verification') return 'Return to corrective action';
    return `Move to ${status}`;
  }

  historyTitle(event: CarDetails['history'][number]): string {
    switch (event.action) {
      case 'Transition': return 'Workflow transition';
      case 'AttachmentAdded': return 'Attachment added';
      case 'AttachmentRemoved': return 'Attachment removed';
      case 'Created': return 'CAR created';
      default: return event.action;
    }
  }

  formatSize(bytes: number): string {
    return bytes < 1024 * 1024
      ? `${Math.max(1, Math.round(bytes / 1024))} KB`
      : `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  save(): void {
    const current = this.car();
    if (!current || this.form.invalid || !this.canSave() || this.saving()) return;
    const value = this.form.getRawValue();
    const request: UpdateCarRequest = {
      rowVersion: current.rowVersion,
      title: value.title,
      description: value.description,
      source: value.source,
      severity: value.severity,
      plant: value.plant,
      line: value.line || null,
      partNumber: value.partNumber || null,
      ownerId: value.ownerId || null,
      approverId: value.approverId || null,
      dueDate: value.dueDate || null,
      containmentAction: value.containmentAction || null,
      rootCause: value.rootCause || null,
      correctiveActionPlan: value.correctiveActionPlan || null,
      verificationNotes: value.verificationNotes || null,
    };
    this.saving.set(true);
    this.error.set(null);
    this.api.updateCar(this.carId, request).subscribe({
      next: (car) => {
        this.setCar(car);
        this.notice.set('Changes saved.');
        this.saving.set(false);
      },
      error: (error: { status?: number }) => {
        this.error.set(error.status === 403
          ? 'Your account cannot edit these fields.'
          : error.status === 409
            ? 'A newer version exists. Use the reload banner to review it.'
            : 'Changes could not be saved. Check the fields and try again.');
        this.saving.set(false);
      },
    });
  }

  runTransition(transition: AvailableTransition): void {
    const comment = this.transitionComment().trim();
    if (transition.requiresComment && !comment) return;
    this.error.set(null);
    this.api.transition(this.carId, transition.toStatus, comment || null).subscribe({
      next: (car) => {
        this.setCar(car);
        this.transitionComment.set('');
        this.notice.set(`CAR moved to ${car.status}.`);
        this.loadTransitions();
      },
      error: (error: { status?: number }) => {
        this.error.set(error.status === 403
          ? 'You are not authorized to perform this workflow action.'
          : 'The workflow action was rejected. Refresh the CAR and check required fields.');
        this.loadTransitions();
      },
    });
  }

  upload(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = input.files;
    if (!files?.length) return;
    this.uploading.set(true);
    this.uploadProgress.set(0);
    this.error.set(null);
    this.api.uploadAttachments(this.carId, files).subscribe({
      next: (event) => {
        if (event.type === HttpEventType.UploadProgress && event.total) {
          this.uploadProgress.set(Math.round((event.loaded / event.total) * 100));
        } else if (event.type === HttpEventType.Response) {
          this.attachments.update((items) => [...(event.body ?? []), ...items]);
          this.refreshCar();
          this.uploading.set(false);
          input.value = '';
        }
      },
      error: (error: { status?: number }) => {
        this.error.set(error.status === 413
          ? 'A file is larger than the 25 MB limit.'
          : 'Upload failed. Check the file type, size, and your access to this CAR.');
        this.uploading.set(false);
        input.value = '';
      },
    });
  }

  download(attachment: CarAttachment): void {
    this.api.downloadAttachment(this.carId, attachment.id).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = attachment.fileName;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: () => this.error.set('The attachment could not be downloaded.'),
    });
  }

  remove(attachment: CarAttachment): void {
    if (!window.confirm(`Remove "${attachment.fileName}" from this CAR?`)) return;
    this.api.removeAttachment(this.carId, attachment.id).subscribe({
      next: () => {
        this.attachments.update((items) => items.filter((item) => item.id !== attachment.id));
        this.refreshCar();
        this.notice.set('Attachment removed from the CAR. The file is retained for audit.');
      },
      error: () => this.error.set('The attachment could not be removed.'),
    });
  }

  private load(): void {
    if (!this.carId) {
      this.error.set('A CAR identifier is required.');
      return;
    }
    this.error.set(null);
    this.api.getCar(this.carId).subscribe({
      next: (car) => {
        this.setCar(car);
        this.loadTransitions();
        this.loadAttachments();
      },
      error: (error: { status?: number }) => this.error.set(
        error.status === 404 ? 'This CAR could not be found.' : 'The CAR could not be loaded.',
      ),
    });
  }

  private setCar(car: CarDetails): void {
    this.car.set(car);
    this.form.patchValue({
      title: car.title ?? '',
      description: car.description ?? '',
      source: car.source,
      severity: car.severity,
      plant: car.plant ?? '',
      line: car.line ?? '',
      partNumber: car.partNumber ?? '',
      ownerId: car.ownerId ?? '',
      approverId: car.approverId ?? '',
      dueDate: car.dueDate ?? '',
      containmentAction: car.containmentAction ?? '',
      rootCause: car.rootCause ?? '',
      correctiveActionPlan: car.correctiveActionPlan ?? '',
      verificationNotes: car.verificationNotes ?? '',
    });
    const basics = this.canEditDraft();
    this.setEnabled(this.form.controls.title, basics);
    this.setEnabled(this.form.controls.description, basics);
    this.setEnabled(this.form.controls.source, basics);
    this.setEnabled(this.form.controls.severity, basics);
    this.setEnabled(this.form.controls.plant, basics);
    this.setEnabled(this.form.controls.line, basics);
    this.setEnabled(this.form.controls.partNumber, basics);
    this.setEnabled(this.form.controls.ownerId, this.canEditOwner());
    this.setEnabled(this.form.controls.approverId, basics);
    this.setEnabled(this.form.controls.dueDate, basics);
    this.setEnabled(this.form.controls.containmentAction, this.canEditStage('Containment'));
    this.setEnabled(this.form.controls.rootCause, this.canEditStage('RootCauseAnalysis'));
    this.setEnabled(this.form.controls.correctiveActionPlan, this.canEditStage('CorrectiveAction'));
    this.setEnabled(this.form.controls.verificationNotes, this.canEditVerification());
  }

  private setEnabled(control: import('@angular/forms').AbstractControl, enabled: boolean): void {
    if (enabled && control.disabled) control.enable({ emitEvent: false });
    else if (!enabled && control.enabled) control.disable({ emitEvent: false });
  }

  private loadTransitions(): void {
    this.api.getTransitions(this.carId).subscribe({
      next: (transitions) => this.transitions.set(transitions),
      error: () => this.transitions.set([]),
    });
  }

  private loadAttachments(): void {
    this.api.getAttachments(this.carId).subscribe({
      next: (attachments) => this.attachments.set(attachments),
      error: () => this.error.set('Attachment metadata could not be loaded.'),
    });
  }

  private refreshCar(): void {
    this.api.getCar(this.carId).subscribe({
      next: (car) => {
        this.setCar(car);
        this.loadTransitions();
      },
      error: () => this.error.set('The CAR timeline could not be refreshed.'),
    });
  }
}
