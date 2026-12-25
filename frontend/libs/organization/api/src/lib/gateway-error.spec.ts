import { HttpErrorResponse } from '@angular/common/http';

import { errorCode } from './gateway-error';

describe('errorCode', () => {
  it('reads the machine-readable code from the gateway error body', () => {
    const error = new HttpErrorResponse({ error: { code: 'concurrent_change' } });

    expect(errorCode(error)).toBe('concurrent_change');
  });

  it('is undefined when the body carries no code', () => {
    expect(errorCode(new HttpErrorResponse({ error: {} }))).toBeUndefined();
    expect(errorCode(new HttpErrorResponse({ error: null }))).toBeUndefined();
  });
});
