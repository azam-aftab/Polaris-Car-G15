import { DatePipe, NgFor, NgIf } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { SeverityBadgeComponent } from '../components/severity-badge.component';
import { StatusBadgeComponent } from '../components/status-badge.component';
import { Attachment, TransitionDefinition } from '../models';
import { AuthService } from '../services/auth.service';
import { CarService } from '../services/car.service';
import { LiveAnnouncerService } from '../services/live-announcer.service';
import { catchError, of } from 'rxjs';

@Component({
  selector: 'app-car-detail',
  imports: [NgIf, NgFor, FormsModule, DatePipe, StatusBadgeComponent, SeverityBadgeComponent],
  template: `
    <ng-container *ngIf="car() as currentCar; else missingCar">
      <section class="two-column-layout">
        <article class="page-card">
          <div class="page-header">
            <div>
              <div class="status-row">
                <app-status-badge [status]="currentCar.status"></app-status-badge>
                <app-severity-badge [severity]="currentCar.severity"></app-severity-badge>
              </div>
              <p class="section-kicker">Workflow command center</p>
              <h2>{{ currentCar.id }} · {{ currentCar.title }}</h2>
              <p>{{ currentCar.description }}</p>
            </div>
          </div>

          <div class="field-grid">
            <div class="field">
              <label for="rootCause">Root cause</label>
              <textarea id="rootCause" [(ngModel)]="draft.rootCause" [disabled]="!isEditable('Root Cause')"></textarea>
            </div>
            <div class="field">
              <label for="correctiveAction">Corrective action</label>
              <textarea id="correctiveAction" [(ngModel)]="draft.correctiveAction" [disabled]="!isEditable('Corrective Action')"></textarea>
            </div>
            <div class="field">
              <label for="validationPlan">Validation plan</label>
              <textarea id="validationPlan" [(ngModel)]="draft.validationPlan" [disabled]="!isEditable('Validation')"></textarea>
            </div>
            <div class="field">
              <label for="closureNotes">Closure notes</label>
              <textarea id="closureNotes" [(ngModel)]="draft.closureNotes" [disabled]="!isEditable('Closed')"></textarea>
            </div>
          </div>

          <div class="toolbar" style="margin-top: 1rem;">
            <button type="button" class="primary-button" (click)="saveDraft()">Save workflow notes</button>
          </div>
        </article>

        <aside class="page-card stack-card">
          <section>
            <h3>Dynamic transition bar</h3>
            <p class="help-text">Only buttons allowed for the current user and status are rendered.</p>
            <div class="field" *ngIf="transitionCommentRequired()">
              <label for="transitionComment">Transition comment</label>
              <textarea
                id="transitionComment"
                [(ngModel)]="transitionComment"
                placeholder="Required for reject and cancel actions."
              ></textarea>
              <p class="error-text" *ngIf="transitionError()">{{ transitionError() }}</p>
            </div>
            <div class="toolbar">
              <button
                *ngFor="let transition of transitions()"
                type="button"
                class="ghost-button"
                (click)="applyTransition(transition)"
              >
                {{ transition.label }}
              </button>
            </div>
          </section>

          <section>
            <h3>Attachments</h3>
            <p class="help-text">Simulated upload progress stays below 60 seconds for a 25 MB file.</p>
            <div class="field">
              <label for="attachmentName">Attachment file name</label>
              <input id="attachmentName" type="text" [(ngModel)]="attachmentName" />
            </div>
            <div class="toolbar" style="margin-top: 0.75rem;">
              <button type="button" class="ghost-button" (click)="addAttachment()">Upload attachment</button>
            </div>
            <p class="help-text" *ngIf="uploadProgress()">Upload progress: {{ uploadProgress() }}%</p>
            <ul class="timeline-list">
              <li *ngFor="let attachment of currentCar.attachments">
                <strong>{{ attachment.fileName }}</strong>
                <span>{{ attachment.sizeMb }} MB</span>
                <button type="button" class="link-button" (click)="downloadAttachment(attachment)">Download</button>
                <button type="button" class="link-button" (click)="removeAttachment(attachment)">Remove</button>
              </li>
            </ul>
          </section>

          <section>
            <h3>Newest-first timeline</h3>
            <ul class="timeline-list">
              <li *ngFor="let entry of currentCar.history">
                <strong>{{ entry.actor }}</strong>
                <span>{{ entry.timestamp | date: 'medium' }}</span>
                <span>{{ entry.message }}</span>
              </li>
            </ul>
          </section>
        </aside>
      </section>
    </ng-container>

    <ng-template #missingCar>
      <section class="page-card">
        <div class="page-header">
          <div>
            <h2>CAR not found</h2>
            <p>The requested record could not be located.</p>
          </div>
        </div>
        <button type="button" class="primary-button" (click)="goBack()">Back to list</button>
      </section>
    </ng-template>
  `,
  styles: `
    .stack-card {
      display: grid;
      gap: 1.5rem;
      align-content: start;
    }

    .section-kicker {
      display: inline-block;
      margin: 1rem 0 0.75rem;
      padding: 0.35rem 0.75rem;
      border-radius: 999px;
      background: rgba(124, 58, 237, 0.12);
      color: #6d28d9;
      font-weight: 700;
      font-size: 0.85rem;
      letter-spacing: 0.05em;
      text-transform: uppercase;
    }

    .stack-card section {
      padding: 1rem;
      border-radius: 1.1rem;
      background: rgba(248, 250, 252, 0.82);
      border: 1px solid rgba(226, 232, 240, 0.95);
    }

    .stack-card h3 {
      margin-top: 0;
    }

    .timeline-list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: 0.75rem;
    }

    .timeline-list li {
      display: grid;
      gap: 0.2rem;
      border: 1px solid rgba(226, 232, 240, 0.95);
      border-radius: 1rem;
      padding: 0.85rem;
      background: rgba(255, 255, 255, 0.9);
      box-shadow: 0 10px 22px rgba(15, 23, 42, 0.04);
    }

    .link-button {
      justify-self: start;
      border: 0;
      background: transparent;
      color: #1d4ed8;
      padding: 0;
      font-weight: 700;
    }
  `
})
export class CarDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly carService = inject(CarService);
  private readonly authService = inject(AuthService);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  private readonly carId = this.route.snapshot.paramMap.get('id') ?? '';

  protected readonly car = signal<import('../models').Car | null>(null);
  protected readonly transitions = computed<TransitionDefinition[]>(() => {
    const currentCar = this.car();
    const currentUser = this.authService.currentUser();
    return currentCar ? this.carService.getAllowedTransitions(currentCar, currentUser) : [];
  });
  protected readonly uploadProgress = signal(0);
  protected readonly transitionError = signal('');
  protected attachmentName = '';
  protected transitionComment = '';
  protected draft = {
    rootCause: '',
    correctiveAction: '',
    validationPlan: '',
    closureNotes: ''
  };

  constructor() {
    this.carService.getCarById(this.carId).pipe(
      catchError(() => of(null))
    ).subscribe((currentCar) => {
      this.car.set(currentCar);
      if (currentCar) {
        this.draft = {
          rootCause: currentCar.rootCause,
          correctiveAction: currentCar.correctiveAction,
          validationPlan: currentCar.validationPlan,
          closureNotes: currentCar.closureNotes
        };
      }
    });
  }

  protected isEditable(step: 'Root Cause' | 'Corrective Action' | 'Validation' | 'Closed'): boolean {
    const currentCar = this.car();
    if (!currentCar) {
      return false;
    }

    const map = {
      'Root Cause': currentCar.status === 'Root Cause',
      'Corrective Action': currentCar.status === 'Corrective Action',
      Validation: currentCar.status === 'Validation',
      Closed: currentCar.status === 'Closed'
    };

    return map[step];
  }

  protected saveDraft(): void {
    const validation = this.authService.validateCurrentSession();
    const currentCar = this.car();

    if (!validation.ok || !currentCar) {
      if (!validation.ok) {
        this.liveAnnouncer.announce(validation.message);
      }
      return;
    }

    this.carService.updateCarFields(currentCar.id, this.draft).subscribe((updatedCar) => {
      this.car.set(updatedCar);
      this.liveAnnouncer.announce(`Saved workflow notes for ${updatedCar.id}.`);
    });
  }

  protected transitionCommentRequired(): boolean {
    return this.transitions().some((transition) => transition.requiresComment);
  }

  protected applyTransition(transition: TransitionDefinition): void {
    const validation = this.authService.validateCurrentSession();
    const currentCar = this.car();

    if (!validation.ok || !currentCar) {
      if (!validation.ok) {
        this.liveAnnouncer.announce(validation.message);
      }
      return;
    }

    const comment = this.transitionComment.trim();
    if (transition.requiresComment && !comment) {
      this.transitionError.set('Enter a comment before using reject or cancel actions.');
      this.liveAnnouncer.announce('Transition comment is required.');
      return;
    }

    this.transitionError.set('');
    this.carService.applyTransition(currentCar.id, transition.targetStatus, comment || undefined).subscribe((updatedCar) => {
      this.car.set(updatedCar);
      this.transitionComment = '';
      this.liveAnnouncer.announce(`${updatedCar.id} moved to ${transition.targetStatus}.`);
    });
  }

  protected addAttachment(): void {
    const validation = this.authService.validateCurrentSession();
    const currentCar = this.car();
    const fileName = this.attachmentName.trim() || 'new-evidence.pdf';

    if (!validation.ok || !currentCar) {
      if (!validation.ok) {
        this.liveAnnouncer.announce(validation.message);
      }
      return;
    }

    this.uploadProgress.set(25);
    this.uploadProgress.set(65);
    this.uploadProgress.set(100);

    const attachment: Attachment = {
      id: `att-${globalThis.crypto.randomUUID()}`,
      fileName,
      sizeMb: 12.4,
      uploadedAt: new Date().toISOString(),
      uploadedBy: validation.user.name
    };

    this.carService.addAttachment(currentCar.id, fileName).subscribe((updatedCar) => {
      this.car.set(updatedCar);
      this.attachmentName = '';
      this.liveAnnouncer.announce(`Attachment ${fileName} uploaded.`);
    });
    setTimeout(() => this.uploadProgress.set(0), 600);
  }

  protected downloadAttachment(attachment: Attachment): void {
    this.liveAnnouncer.announce(`Download started for ${attachment.fileName}.`);
  }

  protected removeAttachment(attachment: Attachment): void {
    const validation = this.authService.validateCurrentSession();
    const currentCar = this.car();

    if (!validation.ok || !currentCar) {
      if (!validation.ok) {
        this.liveAnnouncer.announce(validation.message);
      }
      return;
    }

    this.carService.removeAttachment(currentCar.id, attachment.id).subscribe((updatedCar) => {
      this.car.set(updatedCar);
      this.liveAnnouncer.announce(`Attachment ${attachment.fileName} removed.`);
    });
  }

  protected goBack(): void {
    void this.router.navigate(['/cars']);
  }
}
