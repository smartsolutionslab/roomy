import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { Office, OfficeId, OfficesGateway, Room } from '@roomy/organization-api';
import { type ResultMessage, errorKeyFor, mutation } from '@roomy/shared-data-access';
import { Card, Message, Page } from '@roomy/shared-ui';
import { Observable, catchError, of } from 'rxjs';

import { NewRoom } from './add-room-form';
import { CreateOfficeForm, NewOffice } from './create-office-form';
import { ActiveEditor, OfficeCard, RoomRename } from './office-card';

const notFoundKey = 'organization.edit.notFound';
const rejectionKeys = {
  'office.name_taken': 'organization.edit.nameConflict',
  'office.room_name_taken': 'organization.rooms.nameConflict',
  concurrent_change: 'organization.edit.concurrentChange',
};
const changeRejectionKeys = {
  ...rejectionKeys,
  'office.not_found': notFoundKey,
  'office.room_not_found': notFoundKey,
  404: notFoundKey,
};

@Component({
  selector: 'roomy-offices-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Page, Card, Message, CreateOfficeForm, OfficeCard],
  templateUrl: './offices-page.html',
})
export class OfficesPage {
  private readonly officesGateway = inject(OfficesGateway);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly offices = signal<Office[] | null>(null);
  protected readonly loadFailed = signal(false);

  // One inline editor is open at a time (rename/relocate an office, add a room, rename a room).
  protected readonly activeEditor = signal<ActiveEditor | null>(null);
  protected readonly creation = mutation();
  protected readonly change = mutation();

  private readonly createForm = viewChild.required(CreateOfficeForm);

  constructor() {
    this.loadOffices();
  }

  private loadOffices(): void {
    this.officesGateway
      .listOffices()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        catchError(() => {
          this.loadFailed.set(true);
          return of<Office[]>([]);
        }),
      )
      .subscribe((offices) => this.offices.set(offices));
  }

  protected createOffice({ name, location }: NewOffice): void {
    this.change.clear();
    this.creation.run(() => this.officesGateway.createOffice(name, location), {
      succeeded: (office) => {
        this.offices.update((items) => [office, ...(items ?? [])]);
        this.createForm().reset();
        return { key: 'organization.create.created', params: { name: office.name } };
      },
      failed: (error) => errorKeyFor(error, rejectionKeys, 'organization.create.error'),
    });
  }

  protected openEditor(editor: ActiveEditor): void {
    this.creation.clear();
    this.change.clear();
    this.activeEditor.set(editor);
  }

  protected cancelEdit(): void {
    this.change.clear();
    this.activeEditor.set(null);
  }

  protected renameOffice(office: OfficeId, name: string): void {
    this.runChange(
      () => this.officesGateway.renameOffice(office, name),
      (renamed) => this.officeUpdated(renamed),
    );
  }

  protected relocateOffice(office: OfficeId, location: string): void {
    this.runChange(
      () => this.officesGateway.relocateOffice(office, location),
      (relocated) => this.officeUpdated(relocated),
    );
  }

  protected renameRoom(office: OfficeId, { roomId, name }: RoomRename): void {
    this.runChange(
      () => this.officesGateway.renameRoom(office, roomId, name),
      (updated) => {
        this.replaceOffice(updated);
        return { key: 'organization.rooms.renamed', params: { name } };
      },
    );
  }

  protected addRoom(office: OfficeId, { name, capacity }: NewRoom): void {
    this.runChange(
      () => this.officesGateway.addRoom(office, name, capacity),
      (room) => {
        this.appendRoom(office, room);
        return { key: 'organization.rooms.added', params: { name: room.name } };
      },
      'organization.rooms.error',
    );
  }

  private runChange<T>(
    request: () => Observable<T>,
    apply: (changed: T) => ResultMessage,
    generalErrorKey = 'organization.edit.error',
  ): void {
    this.creation.clear();
    this.change.run(request, {
      succeeded: (changed) => {
        this.activeEditor.set(null);
        return apply(changed);
      },
      failed: (error) => {
        const key = errorKeyFor(error, changeRejectionKeys, generalErrorKey);
        if (key === notFoundKey) {
          this.activeEditor.set(null);
          this.loadOffices();
        }
        return key;
      },
    });
  }

  private officeUpdated(office: Office): ResultMessage {
    this.replaceOffice(office);
    return { key: 'organization.edit.updated', params: { name: office.name } };
  }

  private replaceOffice(office: Office): void {
    this.offices.update((items) =>
      (items ?? []).map((candidate) => (candidate.id === office.id ? office : candidate)),
    );
  }

  private appendRoom(office: OfficeId, room: Room): void {
    this.offices.update((items) =>
      (items ?? []).map((candidate) =>
        candidate.id === office
          ? {
              ...candidate,
              rooms: [...candidate.rooms, room],
              capacity: candidate.capacity + room.capacity,
            }
          : candidate,
      ),
    );
  }
}
