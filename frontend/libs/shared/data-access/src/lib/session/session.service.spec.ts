import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { CurrentUser } from './current-user';
import { SessionService } from './session.service';

describe('SessionService', () => {
  let session: SessionService;
  let httpController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    session = TestBed.inject(SessionService);
    httpController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpController.verify());

  it('starts unloaded with no current user', () => {
    expect(session.loaded()).toBe(false);
    expect(session.failed()).toBe(false);
    expect(session.currentUser()).toBeNull();
  });

  it('exposes the signed-in user and marks the session loaded on success', () => {
    const user: CurrentUser = { name: 'Ada Lovelace', roles: ['administrator'] };

    session.load();
    httpController.expectOne('/bff/user').flush(user);

    expect(session.currentUser()).toEqual(user);
    expect(session.loaded()).toBe(true);
  });

  it('treats a 401 as signed out but still marks the session loaded', () => {
    session.load();
    httpController.expectOne('/bff/user').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(session.currentUser()).toBeNull();
    expect(session.loaded()).toBe(true);
    expect(session.failed()).toBe(false);
  });

  it('reports a server error as a failed check, not as signed out', () => {
    session.load();
    httpController.expectOne('/bff/user').flush(null, { status: 500, statusText: 'Server Error' });

    expect(session.failed()).toBe(true);
    expect(session.loaded()).toBe(false);
  });

  it('reports a network failure as a failed check, not as signed out', () => {
    session.load();
    httpController.expectOne('/bff/user').error(new ProgressEvent('error'));

    expect(session.failed()).toBe(true);
    expect(session.loaded()).toBe(false);
  });

  it('recovers from a failed check when loading again succeeds', () => {
    session.load();
    httpController.expectOne('/bff/user').flush(null, { status: 502, statusText: 'Bad Gateway' });

    session.load();
    expect(session.failed()).toBe(false);
    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });

    expect(session.loaded()).toBe(true);
    expect(session.failed()).toBe(false);
    expect(session.currentUser()?.name).toBe('Ada');
  });

  it('does not ask again once the session is decided', () => {
    session.load();
    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });

    session.load();

    httpController.expectNone('/bff/user');
  });

  it('keeps ensureLoaded waiting through a failed check until a retry decides the session', async () => {
    const userWhenSettled = session.ensureLoaded().then(() => session.currentUser()?.name);
    httpController.expectOne('/bff/user').flush(null, { status: 500, statusText: 'Server Error' });

    session.load();
    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });

    expect(await userWhenSettled).toBe('Ada');
  });

  it('resolves ensureLoaded once the session has settled', async () => {
    const settled = session.ensureLoaded();
    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });

    await settled;

    expect(session.loaded()).toBe(true);
  });

  it('loads the session once for concurrent callers', async () => {
    const first = session.ensureLoaded();
    const second = session.ensureLoaded();

    httpController.expectOne('/bff/user').flush({ name: 'Ada', roles: [] });
    await Promise.all([first, second]);

    expect(session.loaded()).toBe(true);
  });
});
