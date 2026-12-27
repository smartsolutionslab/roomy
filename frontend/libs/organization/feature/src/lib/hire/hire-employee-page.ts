import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { EmployeeRole, EmployeesGateway } from '@roomy/organization-api';
import { errorCode, errorField, errorKeyFor, mutation } from '@roomy/shared-data-access';
import {
  Button,
  DescribedByError,
  FieldError,
  FormField,
  Message,
  Page,
  Select,
} from '@roomy/shared-ui';

import { requiredText } from '../required-text';

// The passwordPolicy of the Keycloak realm (roomy-realm.json). The API does not check it: a shorter
// password would be accepted here and only fail later, while the login is provisioned.
const minimumPasswordLength = 8;

const hireErrorKeys = {
  bad_request: 'organization.hire.invalid',
  400: 'organization.hire.invalid',
};

const refusedFieldKeys = {
  displayName: 'organization.hire.nameRequired',
  email: 'organization.hire.emailInvalid',
  role: 'organization.hire.roleRequired',
  initialPassword: 'organization.hire.passwordRequired',
};

type HireField = keyof typeof refusedFieldKeys;

function isHireField(field: string | undefined): field is HireField {
  return field !== undefined && Object.hasOwn(refusedFieldKeys, field);
}

@Component({
  selector: 'roomy-hire-employee-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslocoDirective,
    ReactiveFormsModule,
    Page,
    FormField,
    Select,
    Message,
    Button,
    FieldError,
    DescribedByError,
  ],
  templateUrl: './hire-employee-page.html',
  styleUrl: './hire-employee-page.css',
})
export class HireEmployeePage {
  private readonly employeesGateway = inject(EmployeesGateway);
  private readonly formBuilder = inject(FormBuilder).nonNullable;

  protected readonly minimumPasswordLength = minimumPasswordLength;
  protected readonly hireForm = this.formBuilder.group({
    displayName: ['', requiredText],
    email: ['', [Validators.required, Validators.email]],
    role: this.formBuilder.control<EmployeeRole | ''>('', Validators.required),
    initialPassword: ['', [...requiredText, Validators.minLength(minimumPasswordLength)]],
  });
  protected readonly attempted = signal(false);
  protected readonly passwordShown = signal(false);
  protected readonly hiring = mutation();

  protected togglePassword(): void {
    this.passwordShown.update((shown) => !shown);
  }

  protected emailErrorKey(): string {
    return this.refusalKey('email') ?? 'organization.hire.emailInvalid';
  }

  protected passwordErrorKey(): string {
    const refusalKey = this.refusalKey('initialPassword');
    if (refusalKey !== undefined) return refusalKey;

    const password = this.hireForm.controls.initialPassword;
    const isBlank = password.hasError('required') || password.hasError('pattern');
    return isBlank ? 'organization.hire.passwordRequired' : 'organization.hire.passwordTooShort';
  }

  protected hire(): void {
    this.attempted.set(true);
    const { displayName, email, role, initialPassword } = this.hireForm.getRawValue();
    if (this.hireForm.invalid || role === '') return;

    this.passwordShown.set(false);
    this.hiring.run(
      () => this.employeesGateway.hire({ displayName, email, role, initialPassword }),
      {
        succeeded: () => {
          this.hireForm.reset();
          this.attempted.set(false);
          return { key: 'organization.hire.started', params: { name: displayName } };
        },
        failed: (error) =>
          this.showAtField(error)
            ? null
            : errorKeyFor(error, hireErrorKeys, 'organization.hire.error'),
      },
    );
  }

  private showAtField(error: HttpErrorResponse): boolean {
    if (errorCode(error) === 'employee.email_taken') {
      this.refuse('email', 'organization.hire.emailTaken');
      return true;
    }

    const field = errorField(error);
    if (!isHireField(field)) return false;

    this.refuse(field, refusedFieldKeys[field]);
    return true;
  }

  // The next change of the control validates it again, which drops the refusal.
  private refuse(field: HireField, key: string): void {
    this.hireForm.controls[field].setErrors({ refused: key });
  }

  private refusalKey(field: HireField): string | undefined {
    return this.hireForm.controls[field].errors?.['refused'] as string | undefined;
  }
}
