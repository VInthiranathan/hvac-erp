import { Injectable, signal } from '@angular/core';
import { ActivatedRouteSnapshot } from '@angular/router';

/** One step of the settings breadcrumb trail. */
export interface SettingsCrumb {
  /** Translation key of the step; `label` wins when set. */
  labelKey: string;
  /** A name known only at run time (a store's), set by the screen through `SettingsTrailService`. */
  label: string | null;
  url: string;
}

/**
 * Builds the trail from the activated route chain: every route whose own configuration has
 * `data.crumb` (a translation key) adds a step, ending at its URL. A step with `data.crumbDetail`
 * shows the name its screen publishes instead, once known.
 *
 * Only a route's own `data` counts: an empty-path child inherits its parent's, which would repeat
 * the step.
 */
export function buildSettingsTrail(
  root: ActivatedRouteSnapshot,
  detail: string | null,
): SettingsCrumb[] {
  const crumbs: SettingsCrumb[] = [];
  const segments: string[] = [];
  for (let route: ActivatedRouteSnapshot | null = root; route; route = route.firstChild) {
    segments.push(...route.url.map((s) => s.path));
    const own = route.routeConfig?.data;
    const labelKey = own?.['crumb'] as string | undefined;
    if (labelKey) {
      crumbs.push({
        labelKey,
        label: own?.['crumbDetail'] ? detail : null,
        url: `/${segments.join('/')}`,
      });
    }
  }
  return crumbs;
}

/** The run-time name of the current settings screen (a store's), for the last breadcrumb step. */
@Injectable({ providedIn: 'root' })
export class SettingsTrailService {
  readonly detail = signal<string | null>(null);
}
