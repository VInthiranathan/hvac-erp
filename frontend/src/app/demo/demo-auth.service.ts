import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import type { AuthError, Session, SupabaseClient, User } from '@supabase/supabase-js';
import type { TotpEnrolment, TotpFactor } from '../core/services/auth.service';

const DEMO_USER = {
  id: '00000000-0000-4000-8000-000000000001',
  email: 'demo@example.com',
  aud: 'authenticated',
  app_metadata: {},
  user_metadata: { full_name: 'Demo user' },
  created_at: '2026-01-01T00:00:00Z',
} as User;

const DEMO_SESSION = {
  access_token: 'demo',
  refresh_token: 'demo',
  token_type: 'bearer',
  expires_in: 3600,
  user: DEMO_USER,
} as Session;

const notInDemo = { name: 'AuthError', message: 'Not available in the demo.' } as AuthError;

/**
 * Stands in for `AuthService` in the try-it demo: the visitor is signed in from the start, and
 * signing in again works with anything. Nothing reaches Supabase.
 */
@Injectable()
export class DemoAuthService {
  private router = inject(Router);
  private readonly user = signal<User | null>(DEMO_USER);

  readonly emailLink = null;
  readonly currentUser = this.user.asReadonly();
  readonly currentSession = computed(() => (this.user() ? DEMO_SESSION : null));
  readonly loading = signal(false).asReadonly();
  readonly isAuthenticated = computed(() => this.user() !== null);

  whenReady(): Promise<void> {
    return Promise.resolve();
  }

  async signIn(_email: string, _password: string): Promise<{ success: boolean; error?: string }> {
    this.user.set(DEMO_USER);
    return { success: true };
  }

  async signOut(): Promise<void> {
    this.user.set(null);
    await this.router.navigate(['/auth/login']);
  }

  pendingPasswordLink(): string | null {
    return null;
  }

  async setPassword(_password: string): Promise<{ error: AuthError | null }> {
    return { error: notInDemo };
  }

  async sendPasswordReset(_email: string): Promise<{ error: AuthError | null }> {
    return { error: notInDemo };
  }

  async needsSecondFactor(): Promise<boolean> {
    return false;
  }

  async listTotpFactors(): Promise<TotpFactor[]> {
    return [];
  }

  async enrolTotp(_name: string): Promise<{ enrolment?: TotpEnrolment; error?: AuthError }> {
    return { error: notInDemo };
  }

  async verifyTotp(_factorId: string, _code: string): Promise<{ error: AuthError | null }> {
    return { error: notInDemo };
  }

  async removeTotp(_factorId: string): Promise<{ error: AuthError | null }> {
    return { error: notInDemo };
  }

  getSupabaseClient(): SupabaseClient {
    throw new Error('The demo has no Supabase client.');
  }
}
