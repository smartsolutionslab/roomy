import { Component, provideZonelessChangeDetection, signal } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importSharedUiTestTransloco } from '../../testing/transloco';

import { InfiniteScroll } from './infinite-scroll';

@Component({
  imports: [InfiniteScroll],
  template: `<roomy-infinite-scroll
    [hasMore]="hasMore"
    [loading]="loading"
    [failed]="failed"
    (loadMore)="loads = loads + 1"
  >
    <p>projected item</p>
  </roomy-infinite-scroll>`,
})
class HostComponent {
  hasMore = true;
  loading = false;
  failed = false;
  loads = 0;
}

@Component({
  imports: [InfiniteScroll],
  template: `<roomy-infinite-scroll
    [hasMore]="hasMore()"
    [loading]="loading()"
    [failed]="failed()"
    (loadMore)="startLoading()"
  />`,
})
class PagingHostComponent {
  readonly hasMore = signal(true);
  readonly loading = signal(false);
  readonly failed = signal(false);
  requests = 0;

  startLoading(): void {
    this.requests += 1;
    this.failed.set(false);
    this.loading.set(true);
  }

  finishLoading(outcome: { hasMore?: boolean; failed?: boolean } = {}): void {
    this.hasMore.set(outcome.hasMore ?? true);
    this.failed.set(outcome.failed ?? false);
    this.loading.set(false);
  }
}

// Behaves like the browser: an observer reports its target once after observe(), and after that only when
// the visibility changes.
class FakeIntersectionObserver {
  static readonly active = new Set<FakeIntersectionObserver>();
  private lastReported: boolean | null = null;

  constructor(private readonly callback: IntersectionObserverCallback) {}

  observe(): void {
    FakeIntersectionObserver.active.add(this);
  }

  disconnect(): void {
    FakeIntersectionObserver.active.delete(this);
  }

  report(isIntersecting: boolean): void {
    if (this.lastReported === isIntersecting) return;

    this.lastReported = isIntersecting;
    this.callback(
      [{ isIntersecting } as IntersectionObserverEntry],
      this as unknown as IntersectionObserver,
    );
  }
}

function layOut({ sentinelVisible }: { sentinelVisible: boolean }): void {
  for (const observer of [...FakeIntersectionObserver.active]) {
    observer.report(sentinelVisible);
  }
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importSharedUiTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('InfiniteScroll', () => {
  it('projects the list and offers a Load more control while more pages remain', async () => {
    await renderHost({ hasMore: true });

    expect(screen.getByText('projected item')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Load more' })).toBeTruthy();
  });

  it('styles the Load more control as a design-system button', async () => {
    await renderHost({ hasMore: true });

    expect(screen.getByRole('button', { name: 'Load more' }).classList).toContain('roomy-button');
  });

  it('emits loadMore when the Load more button is activated', async () => {
    const { fixture } = await renderHost({ hasMore: true });

    await userEvent.click(screen.getByRole('button', { name: 'Load more' }));

    expect(fixture.componentInstance.loads).toBe(1);
  });

  it('disables the control and shows a loading label while a page is in flight', async () => {
    await renderHost({ hasMore: true, loading: true });

    const button = screen.getByRole('button', { name: 'Loading…' });
    expect((button as HTMLButtonElement).disabled).toBe(true);
  });

  it('announces the end of the list and offers no control when no pages remain', async () => {
    await renderHost({ hasMore: false });

    expect(screen.getByText('End of list')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Load more' })).toBeNull();
  });

  it('announces a failed page and offers to try again, keeping the list', async () => {
    const { fixture } = await renderHost({ failed: true });

    expect(screen.getByText('projected item')).toBeTruthy();
    expect(screen.getByRole('alert').textContent).toContain('We could not load more entries.');

    await userEvent.click(screen.getByRole('button', { name: 'Try again' }));

    expect(fixture.componentInstance.loads).toBe(1);
  });

  describe('automatic loading', () => {
    beforeEach(() => {
      FakeIntersectionObserver.active.clear();
      vi.stubGlobal('IntersectionObserver', FakeIntersectionObserver);
    });
    afterEach(() => vi.unstubAllGlobals());

    it('loads the next page when the sentinel scrolls into view', async () => {
      const { fixture } = await renderHost({ hasMore: true });

      layOut({ sentinelVisible: false });
      expect(fixture.componentInstance.loads).toBe(0);

      layOut({ sentinelVisible: true });
      expect(fixture.componentInstance.loads).toBe(1);
    });

    it('waits for an explicit retry after a failed page', async () => {
      const { fixture } = await renderHost({ failed: true });

      layOut({ sentinelVisible: true });

      expect(fixture.componentInstance.loads).toBe(0);
    });

    async function renderPagingHost() {
      const { fixture } = await render(PagingHostComponent, {
        imports: [importSharedUiTestTransloco()],
        providers: [provideZonelessChangeDetection()],
      });
      const host = fixture.componentInstance;

      return {
        host,
        settle: async (visibility: { sentinelVisible: boolean }) => {
          await fixture.whenStable();
          layOut(visibility);
          await fixture.whenStable();
        },
      };
    }

    it('keeps loading while the sentinel stays in view, until no pages remain', async () => {
      const { host, settle } = await renderPagingHost();

      await settle({ sentinelVisible: true });
      expect(host.requests).toBe(1);

      host.finishLoading();
      await settle({ sentinelVisible: true });
      expect(host.requests).toBe(2);

      host.finishLoading({ hasMore: false });
      await settle({ sentinelVisible: true });
      expect(host.requests).toBe(2);
    });

    it('requests nothing more while a page is in flight', async () => {
      const { host, settle } = await renderPagingHost();

      await settle({ sentinelVisible: true });
      await settle({ sentinelVisible: false });
      await settle({ sentinelVisible: true });

      expect(host.requests).toBe(1);
    });

    it('stops once the loaded items push the sentinel out of view', async () => {
      const { host, settle } = await renderPagingHost();

      await settle({ sentinelVisible: true });
      host.finishLoading();
      await settle({ sentinelVisible: false });

      expect(host.requests).toBe(1);
    });

    it('stops at a failed page and continues automatically after a successful retry', async () => {
      const { host, settle } = await renderPagingHost();

      await settle({ sentinelVisible: true });
      host.finishLoading({ failed: true });
      await settle({ sentinelVisible: true });
      await settle({ sentinelVisible: false });
      await settle({ sentinelVisible: true });
      expect(host.requests).toBe(1);

      await userEvent.click(screen.getByRole('button', { name: 'Try again' }));
      expect(host.requests).toBe(2);

      host.finishLoading();
      await settle({ sentinelVisible: true });
      expect(host.requests).toBe(3);
    });
  });
});
