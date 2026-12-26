import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { AdminUser, AdminUsersGateway, UserId } from '@roomy/identity-api';
import { cursorList, errorKeyFor, mutation } from '@roomy/shared-data-access';
import { Button, InfiniteScroll, Message, Page } from '@roomy/shared-ui';

const grantErrorKeys = { 'user.not_found': 'admin.users.grantNotFound' };

@Component({
  selector: 'roomy-admin-users-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, InfiniteScroll, Page, Message, Button],
  templateUrl: './admin-users-page.html',
  styleUrl: './admin-users-page.css',
})
export class AdminUsersPage {
  private readonly adminUsersGateway = inject(AdminUsersGateway);

  // The endless account list: the helper owns the cursor accumulation, so this page declares only the
  // fetch and binds the helper's signals to roomy-infinite-scroll.
  protected readonly list = cursorList<AdminUser>((cursor) =>
    this.adminUsersGateway.getAll(cursor),
  );

  protected readonly confirmingUserId = signal<UserId | null>(null);
  protected readonly granting = mutation();
  private readonly feedback = viewChild.required<ElementRef<HTMLElement>>('feedback');

  protected requestGrant(account: AdminUser): void {
    this.granting.clear();
    this.confirmingUserId.set(account.userId);
  }

  protected cancelGrant(): void {
    this.confirmingUserId.set(null);
  }

  protected confirmGrant(account: AdminUser): void {
    this.granting.run(() => this.adminUsersGateway.grantAdministrator(account.userId), {
      succeeded: () => {
        this.list.update((accounts) =>
          accounts.map((candidate) =>
            candidate.userId === account.userId
              ? { ...candidate, role: 'administrator' }
              : candidate,
          ),
        );
        this.closeConfirmation();
        return { key: 'admin.users.grantSuccess', params: { name: account.displayName } };
      },
      failed: (error) => {
        this.closeConfirmation();
        return errorKeyFor(error, grantErrorKeys, 'admin.users.grantError');
      },
    });
  }

  // The confirmation buttons disappear, so focus moves to the message about the outcome.
  private closeConfirmation(): void {
    this.confirmingUserId.set(null);
    this.feedback().nativeElement.focus();
  }
}
