export type EmployeeRole = 'Employee' | 'Administrator';

// initialPassword is a transient secret sent once to seed the login; it is never stored client-side.
export interface HireEmployeeDetails {
  readonly displayName: string;
  readonly email: string;
  readonly role: EmployeeRole;
  readonly initialPassword: string;
}
