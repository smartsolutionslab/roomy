import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { DirectoryEmployee, EmployeesGateway } from '@roomy/organization-api';
import { cursorList, type ResultMessage } from '@roomy/shared-data-access';
import { Button, FormField, InfiniteScroll, Message, Page } from '@roomy/shared-ui';
import { Subject, debounceTime, distinctUntilChanged, map } from 'rxjs';

@Component({
  selector: 'roomy-employee-directory-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Page, FormField, InfiniteScroll, Message, Button],
  templateUrl: './employee-directory-page.html',
})
export class EmployeeDirectoryPage {
  private readonly gateway = inject(EmployeesGateway);

  private readonly searchInput = new Subject<string>();
  private readonly query = signal('');
  private readonly searchField = viewChild<ElementRef<HTMLInputElement>>('searchField');

  protected readonly list = cursorList<DirectoryEmployee>((cursor) =>
    this.gateway.list(this.query(), cursor),
  );
  protected readonly employees = computed(() => this.list.items() ?? []);

  protected readonly status = computed<ResultMessage | null>(() => {
    if (this.list.failed()) return null;
    if (this.list.loading()) return { key: 'organization.directory.loading' };

    const count = this.employees().length;
    if (count === 0) {
      return { key: `organization.directory.${this.query() ? 'noMatches' : 'empty'}` };
    }
    return {
      key: `organization.directory.${this.list.hasMore() ? 'listedWithMore' : 'listed'}`,
      params: { count },
    };
  });

  constructor() {
    this.searchInput
      .pipe(
        debounceTime(250),
        map((text) => text.trim()),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((query) => {
        this.query.set(query);
        this.list.reload();
      });
  }

  protected search(text: string): void {
    this.searchInput.next(text);
  }

  // The retry button disappears with the error, so focus moves back to the search field.
  protected retry(): void {
    this.list.loadMore();
    this.searchField()?.nativeElement.focus();
  }
}
