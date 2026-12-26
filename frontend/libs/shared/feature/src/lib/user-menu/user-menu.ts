import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { SessionService } from '@roomy/shared-data-access';
import { Avatar } from '@roomy/shared-ui';

// The signed-in user's account control: an avatar button that toggles a dropdown with the user's name
// and a sign-out action. It is a disclosure, not an ARIA menu, and closes on outside click or Escape.
// Reads the user from the session; renders nothing when signed out, so it is safe to place
// unconditionally in the shell.
@Component({
  selector: 'roomy-user-menu',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Avatar],
  templateUrl: './user-menu.html',
  styleUrl: './user-menu.css',
})
export class UserMenu {
  private readonly session = inject(SessionService);
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');

  protected readonly currentUser = this.session.currentUser;
  protected readonly isAdmin = this.session.isAdministrator;
  protected readonly open = signal(false);

  constructor() {
    effect((onCleanup) => {
      if (!this.open()) return;

      const listening = new AbortController();
      const { signal: whileOpen } = listening;
      this.document.addEventListener('click', (event) => this.onDocumentClick(event), {
        signal: whileOpen,
      });
      this.document.addEventListener('keydown', (event) => this.onDocumentKeydown(event), {
        signal: whileOpen,
      });
      onCleanup(() => listening.abort());
    });
  }

  protected toggle(): void {
    this.open.update((isOpen) => !isOpen);
  }

  private onDocumentClick(event: MouseEvent): void {
    if (this.host.nativeElement.contains(event.target as Node)) return;

    this.open.set(false);
    if (!this.isFocusOnAnotherControl()) this.focusTrigger();
  }

  private onDocumentKeydown(event: KeyboardEvent): void {
    if (event.key !== 'Escape') return;

    this.open.set(false);
    this.focusTrigger();
  }

  // A click beside every control leaves the focus on <body> or on a container with tabindex="-1", such as
  // <main>. Only a control that is part of the tab order may keep it.
  private isFocusOnAnotherControl(): boolean {
    const focused = this.document.activeElement as HTMLElement | null;
    return focused !== null && focused.tabIndex >= 0 && !this.host.nativeElement.contains(focused);
  }

  private focusTrigger(): void {
    this.trigger()?.nativeElement.focus();
  }
}
