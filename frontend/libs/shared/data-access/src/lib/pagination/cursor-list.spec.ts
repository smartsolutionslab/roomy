import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';

import { CursorList, PageFetch, cursorList } from './cursor-list';
import { Page } from './page';

function page<T>(items: T[], nextCursor: string | null = null): Page<T> {
  return { items, nextCursor };
}

function create<T>(fetch: PageFetch<T>, options?: { autoLoad?: boolean }): CursorList<T> {
  return TestBed.runInInjectionContext(() => cursorList(fetch, options));
}

describe('cursorList', () => {
  it('auto-loads the first page with no cursor and exposes its items', () => {
    const list = create((cursor) => of(page(cursor === undefined ? ['a', 'b'] : [], null)));

    expect(list.items()).toEqual(['a', 'b']);
    expect(list.loading()).toBe(false);
    expect(list.hasMore()).toBe(false);
  });

  it('keeps loading true while the first page is in flight', () => {
    const subject = new Subject<Page<string>>();
    const list = create(() => subject);

    expect(list.loading()).toBe(true);
    expect(list.items()).toBeNull();

    subject.next(page(['a'], null));
    subject.complete();

    expect(list.loading()).toBe(false);
    expect(list.items()).toEqual(['a']);
  });

  it('appends each next page and stops once nextCursor is null', () => {
    const fetch = vi.fn<PageFetch<string>>((cursor) =>
      of(cursor === undefined ? page(['a'], 'cursor-2') : page(['b'], null)),
    );
    const list = create(fetch);

    expect(list.items()).toEqual(['a']);
    expect(list.hasMore()).toBe(true);

    list.loadMore();

    expect(list.items()).toEqual(['a', 'b']);
    expect(list.hasMore()).toBe(false);

    list.loadMore();

    expect(list.items()).toEqual(['a', 'b']);
    expect(fetch).toHaveBeenCalledTimes(2);
  });

  it('does not start a second fetch while a page is in flight', () => {
    const fetch = vi.fn<PageFetch<string>>(() => new Subject<Page<string>>());
    const list = create(fetch);

    list.loadMore();

    expect(fetch).toHaveBeenCalledTimes(1);
    expect(list.loading()).toBe(true);
  });

  it('reset cancels the in-flight request, discards its late response and reloads', () => {
    const subjects: Subject<Page<string>>[] = [];
    const list = create(() => {
      const subject = new Subject<Page<string>>();
      subjects.push(subject);
      return subject;
    });

    list.reset();

    expect(subjects.length).toBe(2);

    // The first request was cancelled by reset; its late emission must be ignored.
    subjects[0].next(page(['stale'], null));
    expect(list.items()).toBeNull();

    subjects[1].next(page(['fresh'], null));
    subjects[1].complete();
    expect(list.items()).toEqual(['fresh']);
  });

  describe('reload', () => {
    function createWithRequests() {
      const requests: { cursor: string | undefined; response: Subject<Page<string>> }[] = [];
      const list = create<string>((cursor) => {
        const response = new Subject<Page<string>>();
        requests.push({ cursor, response });
        return response;
      });
      return { list, requests };
    }

    it('keeps the items while the first page is in flight, then replaces them', () => {
      const { list, requests } = createWithRequests();
      requests[0].response.next(page(['a'], 'cursor-2'));

      list.reload();

      expect(requests[1].cursor).toBeUndefined();
      expect(list.items()).toEqual(['a']);
      expect(list.loading()).toBe(true);

      requests[1].response.next(page(['b'], null));

      expect(list.items()).toEqual(['b']);
      expect(list.loading()).toBe(false);
      expect(list.hasMore()).toBe(false);
    });

    it('reloads a list that had ended', () => {
      const { list, requests } = createWithRequests();
      requests[0].response.next(page(['a'], null));

      list.reload();
      requests[1].response.next(page(['b'], 'cursor-2'));

      expect(list.items()).toEqual(['b']);
      expect(list.hasMore()).toBe(true);
    });

    it('ignores the late response of an earlier reload', () => {
      const { list, requests } = createWithRequests();
      requests[0].response.next(page(['a'], null));

      list.reload();
      list.reload();
      requests[2].response.next(page(['newer'], null));
      requests[1].response.next(page(['older'], null));

      expect(list.items()).toEqual(['newer']);
    });

    it('keeps the items when it fails, and a retry replaces them', () => {
      const { list, requests } = createWithRequests();
      requests[0].response.next(page(['a'], 'cursor-2'));

      list.reload();
      requests[1].response.error(new Error('boom'));

      expect(list.failed()).toBe(true);
      expect(list.items()).toEqual(['a']);

      list.loadMore();
      expect(requests[2].cursor).toBeUndefined();
      requests[2].response.next(page(['b'], null));

      expect(list.failed()).toBe(false);
      expect(list.items()).toEqual(['b']);
    });
  });

  it('clear empties the list without fetching', () => {
    const fetch = vi.fn<PageFetch<string>>(() => of(page(['a'], 'cursor-2')));
    const list = create(fetch);

    list.clear();

    expect(list.items()).toBeNull();
    expect(list.loading()).toBe(false);
    expect(fetch).toHaveBeenCalledTimes(1);
  });

  it('update replaces the accumulated items, and is a no-op before the first page', () => {
    const subject = new Subject<Page<string>>();
    const list = create(() => subject, { autoLoad: false });

    list.update((items) => [...items, 'x']);
    expect(list.items()).toBeNull();

    list.loadMore();
    subject.next(page(['a', 'b'], null));
    subject.complete();

    list.update((items) => items.filter((item) => item !== 'a'));
    expect(list.items()).toEqual(['b']);
  });

  it('flips failed and clears loading on error, then can retry', () => {
    let calls = 0;
    const list = create<string>(() => {
      calls += 1;
      return calls === 1 ? throwError(() => new Error('boom')) : of(page(['a'], null));
    });

    expect(list.failed()).toBe(true);
    expect(list.loading()).toBe(false);

    list.loadMore();

    expect(list.failed()).toBe(false);
    expect(list.items()).toEqual(['a']);
  });

  it('leaves items at null when the first page fails, so it is not mistaken for an empty list', () => {
    const list = create<string>(() => throwError(() => new Error('boom')));

    expect(list.failed()).toBe(true);
    expect(list.items()).toBeNull();
  });

  it('keeps the loaded items when a further page fails and retries it with the same cursor', () => {
    const responses = [
      of(page(['a'], 'cursor-2')),
      throwError(() => new Error('boom')),
      of(page(['b'], null)),
    ];
    const cursors: (string | undefined)[] = [];
    const list = create<string>((cursor) => {
      cursors.push(cursor);
      return responses[cursors.length - 1];
    });

    list.loadMore();

    expect(list.failed()).toBe(true);
    expect(list.items()).toEqual(['a']);
    expect(list.hasMore()).toBe(true);

    list.loadMore();

    expect(list.failed()).toBe(false);
    expect(list.items()).toEqual(['a', 'b']);
    expect(cursors).toEqual([undefined, 'cursor-2', 'cursor-2']);
  });

  it('does not fetch until asked when autoLoad is false', () => {
    const fetch = vi.fn<PageFetch<string>>(() => of(page(['a'], null)));
    const list = create(fetch, { autoLoad: false });

    expect(fetch).not.toHaveBeenCalled();
    expect(list.items()).toBeNull();

    list.loadMore();

    expect(fetch).toHaveBeenCalledTimes(1);
    expect(list.items()).toEqual(['a']);
  });
});
