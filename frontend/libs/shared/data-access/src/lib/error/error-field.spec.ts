import { HttpErrorResponse } from '@angular/common/http';

import { errorField } from './error-field';

describe('errorField', () => {
  it('returns the field that the gateway error body names', () => {
    const error = new HttpErrorResponse({ error: { code: 'bad_request', field: 'email' } });

    expect(errorField(error)).toBe('email');
  });

  it('is undefined when the body names no field or is absent', () => {
    expect(errorField(new HttpErrorResponse({ error: { code: 'bad_request' } }))).toBeUndefined();
    expect(errorField(new HttpErrorResponse({ error: null }))).toBeUndefined();
  });
});
