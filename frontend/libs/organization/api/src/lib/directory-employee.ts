import type { Brand } from '@roomy/util';

import type { EmployeeResponse } from './generated';

export type EmployeeId = Brand<string, 'EmployeeId'>;
export const employeeId = (value: string): EmployeeId => value as EmployeeId;

export interface DirectoryEmployee {
  readonly id: EmployeeId;
  readonly name: string;
}

export function toDirectoryEmployee(response: EmployeeResponse): DirectoryEmployee {
  return { id: employeeId(response.employeeId), name: response.name };
}
