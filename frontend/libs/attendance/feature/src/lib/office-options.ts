import { BookableOffice } from '@roomy/attendance-api';
import type { SelectOption } from '@roomy/shared-ui';

export function officeOptions(offices: readonly BookableOffice[]): SelectOption[] {
  return offices.map((office) => ({ value: office.id, label: office.name }));
}
