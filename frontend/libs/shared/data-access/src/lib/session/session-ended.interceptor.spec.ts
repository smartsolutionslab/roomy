import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { sessionEndedInterceptor } from './session-ended.interceptor';
import { SessionService } from './session.service';

const unauthorized = { status: 401, statusText: 'Unauthorized' };

describe('sessionEndedInterceptor', () => {
  let session: SessionService;
  let httpController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionEndedInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    session = TestBed.inject(SessionService);
    httpController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpController.verify());

  function signIn(): void {
    session.load();
    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });
  }

  function failedStatusOf(url: string, answer: { status: number; statusText: string }) {
    const receivedStatus = vi.fn();
    TestBed.inject(HttpClient)
      .get(url)
      .subscribe({ error: (error) => receivedStatus(error.status) });
    httpController.expectOne(url).flush(null, answer);
    return receivedStatus;
  }

  it('reports the end of the session on a 401, keeps the user and passes the error on', () => {
    signIn();
    expect(session.ended()).toBe(false);

    const receivedStatus = failedStatusOf('/offices', unauthorized);

    expect(session.ended()).toBe(true);
    expect(session.currentUser()?.name).toBe('Ada');
    expect(receivedStatus).toHaveBeenCalledExactlyOnceWith(401);
  });

  it.each([
    { status: 403, statusText: 'Forbidden' },
    { status: 500, statusText: 'Server Error' },
  ])('does not take a $status for the end of the session', (answer) => {
    signIn();

    const receivedStatus = failedStatusOf('/offices', answer);

    expect(session.ended()).toBe(false);
    expect(receivedStatus).toHaveBeenCalledExactlyOnceWith(answer.status);
  });

  it('does not take the 401 of a translation file for the end of the session', () => {
    signIn();

    failedStatusOf('/i18n/en.json', unauthorized);

    expect(session.ended()).toBe(false);
  });

  it('takes the 401 of the session check at the start for signed out, not for ended', () => {
    session.load();
    httpController.expectOne('/bff/user').flush(null, unauthorized);

    expect(session.loaded()).toBe(true);
    expect(session.currentUser()).toBeNull();
    expect(session.ended()).toBe(false);
  });
});
