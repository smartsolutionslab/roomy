import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Room } from '@roomy/organization-api';
import { Button } from '@roomy/shared-ui';

import { TextEditor } from './text-editor';

@Component({
  selector: 'roomy-room-row',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button, TextEditor],
  templateUrl: './room-row.html',
  styleUrl: './room-row.css',
})
export class RoomRow {
  readonly room = input.required<Room>();
  readonly renaming = input(false);
  readonly pending = input(false);
  readonly errorKey = input<string | null>(null);
  readonly rename = output();
  readonly save = output<string>();
  readonly cancelEdit = output();
}
