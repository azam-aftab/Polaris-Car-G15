import { Component, computed } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthStore } from './core/auth.store';
import { ConflictStore } from './core/conflict.store';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  readonly canCreate = computed(() =>
    this.auth.currentUser()?.roles.includes('Car.Initiator') === true,
  );

  constructor(
    readonly auth: AuthStore,
    readonly conflicts: ConflictStore,
    private readonly router: Router,
  ) {}

  logout(): void {
    this.auth.clear();
    this.conflicts.dismiss();
    void this.router.navigateByUrl('/login');
  }
}
