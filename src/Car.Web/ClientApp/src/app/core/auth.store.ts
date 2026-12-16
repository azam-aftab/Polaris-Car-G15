import { HttpClient } from '@angular/common/http';
import { Injectable, computed, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LoginResponse, MeResponse } from './models';

@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly accessTokenState = signal<string | null>(null);
  private readonly currentUserState = signal<MeResponse | null>(null);

  readonly accessToken = this.accessTokenState.asReadonly();
  readonly currentUser = this.currentUserState.asReadonly();
  readonly isAuthenticated = computed(() => this.accessTokenState() !== null);

  constructor(private readonly http: HttpClient) {}

  async login(username: string, password: string): Promise<void> {
    const response = await firstValueFrom(
      this.http.post<LoginResponse>('/auth/login', { username, password }),
    );
    this.accessTokenState.set(response.accessToken);
    try {
      this.currentUserState.set(await firstValueFrom(this.http.get<MeResponse>('/api/v1/me')));
    } catch (error) {
      this.clear();
      throw error;
    }
  }

  clear(): void {
    this.accessTokenState.set(null);
    this.currentUserState.set(null);
  }
}
