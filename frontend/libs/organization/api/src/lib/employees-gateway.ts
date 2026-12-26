import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { mapPage, type Page } from '@roomy/shared-data-access';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';

import { toDirectoryEmployee } from './directory-employee';
import type { DirectoryEmployee } from './directory-employee';
import { toHiredEmployee } from './employee';
import type { HireEmployeeDetails, HiredEmployee } from './employee';
import { ApiConfiguration, hireEmployee, listEmployees } from './generated';

@Injectable({ providedIn: 'root' })
export class EmployeesGateway {
  private readonly http = inject(HttpClient);
  private readonly config = inject(ApiConfiguration);

  // A blank query sends no `q` and returns the whole directory by name.
  list(query = '', cursor?: string): Observable<Page<DirectoryEmployee>> {
    return listEmployees(this.http, this.config.rootUrl, { q: query || undefined, cursor }).pipe(
      map((response) => mapPage(response.body, toDirectoryEmployee)),
    );
  }

  // Resolves on 202: the employee is recorded and provisioning has started; convergence is async and not observed here.
  hire(details: HireEmployeeDetails): Observable<HiredEmployee> {
    return hireEmployee(this.http, this.config.rootUrl, { body: details }).pipe(
      map((response) => toHiredEmployee(response.body)),
    );
  }
}
