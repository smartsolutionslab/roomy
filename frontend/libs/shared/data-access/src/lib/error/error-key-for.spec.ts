import { HttpErrorResponse } from '@angular/common/http';

import { errorKeyFor } from './error-key-for';

const keys = { name_taken: 'page.nameTaken', 404: 'page.notFound', 409: 'page.conflict' };

function rejected(status: number, code?: string): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: code === undefined ? null : { code } });
}

describe('errorKeyFor', () => {
  it('prefers the error code over the status', () => {
    expect(errorKeyFor(rejected(409, 'name_taken'), keys, 'page.error')).toBe('page.nameTaken');
  });

  it('uses the status when the code is missing or unknown', () => {
    expect(errorKeyFor(rejected(404), keys, 'page.error')).toBe('page.notFound');
    expect(errorKeyFor(rejected(404, 'something_new'), keys, 'page.error')).toBe('page.notFound');
  });

  it('falls back when neither the code nor the status is known', () => {
    expect(errorKeyFor(rejected(500, 'something_new'), keys, 'page.error')).toBe('page.error');
  });
});
