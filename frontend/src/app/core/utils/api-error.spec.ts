import { HttpErrorResponse } from '@angular/common/http';
import { apiErrorMessage } from './api-error';

const problem = (status: number, detail?: string) =>
  new HttpErrorResponse({ status, error: detail === undefined ? null : { title: 'x', detail } });

describe('apiErrorMessage', () => {
  it("shows the server's explanation for a refused request", () => {
    expect(apiErrorMessage(problem(400, 'A company needs at least one Admin.'), 'fallback')).toBe(
      'A company needs at least one Admin.',
    );
    expect(apiErrorMessage(problem(409, 'Already a member.'), 'fallback')).toBe(
      'Already a member.',
    );
    expect(apiErrorMessage(problem(404, 'Member 7 was not found.'), 'fallback')).toBe(
      'Member 7 was not found.',
    );
  });

  it('falls back when there is no usable detail or the failure is not a refusal', () => {
    expect(apiErrorMessage(problem(400), 'fallback')).toBe('fallback');
    expect(apiErrorMessage(problem(500, 'An unexpected error occurred.'), 'fallback')).toBe(
      'fallback',
    );
    expect(apiErrorMessage(new HttpErrorResponse({ status: 0 }), 'fallback')).toBe('fallback');
    expect(apiErrorMessage(new Error('boom'), 'fallback')).toBe('fallback');
  });

  it('stays silent on a 403, which the forbidden interceptor already reports', () => {
    expect(apiErrorMessage(problem(403, 'Your role is not allowed.'), 'fallback')).toBeNull();
  });
});
