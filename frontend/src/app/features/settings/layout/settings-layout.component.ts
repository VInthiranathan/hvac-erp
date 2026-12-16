import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map, startWith } from 'rxjs';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { TranslocoModule } from '@jsverse/transloco';
import { buildSettingsTrail, SettingsTrailService } from './settings-trail';

/**
 * The frame of every settings screen: a breadcrumb trail (Settings › Company › Stores › Milan)
 * above the routed screen, so one can always see which level a setting belongs to and climb back.
 */
@Component({
  selector: 'hvac-settings-layout',
  imports: [RouterOutlet, RouterLink, MatIconModule, TranslocoModule],
  template: `
    @if (trail().length > 1) {
      <nav class="settings-trail" [attr.aria-label]="'settingsTree.trail' | transloco">
        <ol>
          @for (crumb of trail(); track crumb.url; let last = $last) {
            <li>
              @if (last) {
                <span aria-current="page">{{ crumb.label ?? (crumb.labelKey | transloco) }}</span>
              } @else {
                <a [routerLink]="crumb.url">{{ crumb.label ?? (crumb.labelKey | transloco) }}</a>
                <mat-icon aria-hidden="true">chevron_right</mat-icon>
              }
            </li>
          }
        </ol>
      </nav>
    }
    <router-outlet />
  `,
  styles: `
    .settings-trail {
      max-width: 1120px;
      margin: 0 auto;
      padding: 16px 24px 0;

      @media (max-width: 599px) {
        padding: 12px 12px 0;
      }

      ol {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: 2px;
        margin: 0;
        padding: 0;
        list-style: none;
        font: var(--mat-sys-body-medium);
        color: var(--mat-sys-on-surface-variant);
      }

      li {
        display: inline-flex;
        align-items: center;
      }

      a {
        color: var(--mat-sys-primary);
        text-decoration: none;

        &:hover,
        &:focus-visible {
          text-decoration: underline;
        }
      }

      mat-icon {
        width: 18px;
        height: 18px;
        font-size: 18px;
      }

      [aria-current] {
        color: var(--mat-sys-on-surface);
        font-weight: 500;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsLayoutComponent {
  private router = inject(Router);
  private detail = inject(SettingsTrailService).detail;

  private readonly navigated = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.routerState.snapshot.root),
      startWith(this.router.routerState.snapshot.root),
    ),
    { requireSync: true },
  );

  protected readonly trail = computed(() => buildSettingsTrail(this.navigated(), this.detail()));
}
