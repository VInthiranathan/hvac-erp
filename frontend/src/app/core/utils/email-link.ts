/**
 * What an e-mailed Supabase Auth link (invitation, password recovery) brought the app back with.
 * Supabase appends the outcome to the redirect URL — the session tokens and the link `type` in the
 * fragment on success, `error` / `error_code` / `error_description` (fragment or query) on failure —
 * and its client consumes the fragment on start-up, so it must be read before the client exists.
 */
export interface EmailLink {
  /** `invite` / `recovery`, or another Supabase link type; null when the URL carries none. */
  type: string | null;
  /** True when the link signed someone in (tokens present, no error). */
  signedIn: boolean;
  /** Supabase's error code (e.g. `otp_expired`) when the link was refused. */
  errorCode: string | null;
}

/** Reads the outcome of an e-mailed auth link from a URL; null when the URL is not such a landing. */
export function readEmailLink(href: string): EmailLink | null {
  const url = new URL(href);
  const fragment = new URLSearchParams(url.hash.replace(/^#/, ''));
  const get = (key: string) => fragment.get(key) ?? url.searchParams.get(key);

  const error = get('error') ?? get('error_code') ?? get('error_description');
  if (error !== null) {
    return { type: get('type'), signedIn: false, errorCode: get('error_code') ?? get('error') };
  }
  if (fragment.has('access_token')) {
    return { type: fragment.get('type'), signedIn: true, errorCode: null };
  }
  return null;
}
