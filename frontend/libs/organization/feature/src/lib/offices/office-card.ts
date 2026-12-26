import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Office, OfficeId, Room, RoomId } from '@roomy/organization-api';
import { Button } from '@roomy/shared-ui';

import { AddRoomForm, NewRoom } from './add-room-form';
import { RoomRow } from './room-row';
import { TextEditor } from './text-editor';

export type ActiveEditor =
  | { kind: 'rename-office'; officeId: OfficeId }
  | { kind: 'relocate-office'; officeId: OfficeId }
  | { kind: 'add-room'; officeId: OfficeId }
  | { kind: 'rename-room'; officeId: OfficeId; roomId: RoomId };

export interface RoomRename {
  readonly roomId: RoomId;
  readonly name: string;
}

type OfficeEditorKind = Exclude<ActiveEditor['kind'], 'rename-room'>;

@Component({
  selector: 'roomy-office-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button, TextEditor, AddRoomForm, RoomRow],
  templateUrl: './office-card.html',
  styleUrl: './office-card.css',
})
export class OfficeCard {
  readonly office = input.required<Office>();
  readonly editor = input<ActiveEditor | null>(null);
  readonly pending = input(false);
  readonly errorKey = input<string | null>(null);

  readonly editOpen = output<ActiveEditor>();
  readonly officeRename = output<string>();
  readonly officeRelocate = output<string>();
  readonly roomAdd = output<NewRoom>();
  readonly roomRename = output<RoomRename>();
  readonly editCancel = output();

  protected readonly isRenamingOffice = computed(() => this.isOfficeEditor('rename-office'));
  protected readonly isRelocatingOffice = computed(() => this.isOfficeEditor('relocate-office'));
  protected readonly isAddingRoom = computed(() => this.isOfficeEditor('add-room'));

  protected isRenamingRoom(room: Room): boolean {
    const editor = this.editor();
    return (
      editor?.kind === 'rename-room' &&
      editor.officeId === this.office().id &&
      editor.roomId === room.id
    );
  }

  protected openEditor(kind: OfficeEditorKind): void {
    this.editOpen.emit({ kind, officeId: this.office().id });
  }

  protected openRoomEditor(room: Room): void {
    this.editOpen.emit({ kind: 'rename-room', officeId: this.office().id, roomId: room.id });
  }

  private isOfficeEditor(kind: OfficeEditorKind): boolean {
    const editor = this.editor();
    return editor?.kind === kind && editor.officeId === this.office().id;
  }
}
