import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { SessionService } from '@roomy/shared-data-access';
import { currentPageLoginUrl } from '@roomy/shared-feature';
import { Button, Message } from '@roomy/shared-ui';

@Component({
  selector: 'roomy-session-ended-banner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button, Message],
  templateUrl: './session-ended-banner.html',
  styleUrl: './session-ended-banner.css',
  host: {
    '[class.banner]': 'ended()',
    '[class.roomy-visually-hidden]': '!ended()',
  },
})
export class SessionEndedBanner {
  protected readonly ended = inject(SessionService).ended;
  protected readonly loginUrl = currentPageLoginUrl();
}
