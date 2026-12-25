import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { SessionService } from '@roomy/shared-data-access';
import { Button, Message, RoomyLogo } from '@roomy/shared-ui';

@Component({
  selector: 'roomy-session-gate',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button, Message, RoomyLogo],
  templateUrl: './session-gate.html',
  styleUrl: './session-gate.css',
})
export class SessionGate {
  private readonly session = inject(SessionService);

  protected readonly failed = this.session.failed;
  // The button stays in place during a retry, so a keyboard user does not lose the focus.
  protected readonly retried = signal(false);

  protected retry(): void {
    this.retried.set(true);
    this.session.load();
  }
}
