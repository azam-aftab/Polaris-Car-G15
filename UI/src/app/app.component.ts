import { NgIf } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './services/auth.service';
import { LiveAnnouncerService } from './services/live-announcer.service';

@Component({
  selector: 'app-root',
  imports: [NgIf, RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly liveAnnouncer = inject(LiveAnnouncerService);

  protected readonly currentUser = this.authService.currentUser;
  protected readonly accessToken = this.authService.accessToken;
  protected readonly tokenValidation = this.authService.tokenValidation;
  protected readonly liveMessage = this.liveAnnouncer.message;

  protected signOut(): void {
    this.authService.signOut();
    this.liveAnnouncer.announce('Signed out successfully.');
    void this.router.navigate(['/login']);
  }
}
