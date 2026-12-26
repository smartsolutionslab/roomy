import type {
  OfficeId as AttendanceOfficeId,
  RoomId as AttendanceRoomId,
} from '@roomy/attendance-api';
import type { OfficeId, RoomId } from '@roomy/organization-api';

describe('Identifiers of different contexts', () => {
  it('are not interchangeable, although they have the same name', () => {
    expectTypeOf<AttendanceOfficeId>().not.toExtend<OfficeId>();
    expectTypeOf<AttendanceRoomId>().not.toExtend<RoomId>();
  });
});
