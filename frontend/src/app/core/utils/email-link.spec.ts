import { readEmailLink } from './email-link';

const base = 'https://app.example.test/auth/set-password';

describe('readEmailLink', () => {
  it('reads a successful invitation from the fragment', () => {
    expect(
      readEmailLink(
        `${base}#access_token=a&expires_in=3600&refresh_token=r&token_type=bearer&type=invite`,
      ),
    ).toEqual({ type: 'invite', signedIn: true, errorCode: null });
  });

  it('reads a successful recovery link', () => {
    expect(readEmailLink(`${base}#access_token=a&refresh_token=r&type=recovery`)?.type).toBe(
      'recovery',
    );
  });

  it('reads an expired link, from the fragment or the query string', () => {
    const expired = { type: null, signedIn: false, errorCode: 'otp_expired' };
    expect(
      readEmailLink(
        `${base}#error=access_denied&error_code=otp_expired&error_description=Email+link+is+invalid+or+has+expired`,
      ),
    ).toEqual(expired);
    expect(readEmailLink(`${base}?error=access_denied&error_code=otp_expired`)).toEqual(expired);
  });

  it('is null for an ordinary URL', () => {
    expect(readEmailLink(base)).toBeNull();
    expect(readEmailLink('https://app.example.test/quotes?tab=2#top')).toBeNull();
  });
});
