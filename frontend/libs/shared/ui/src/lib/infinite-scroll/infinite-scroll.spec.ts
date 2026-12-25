import { Component, provideZonelessChangeDetection } from '@angular/core';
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
  });
});
