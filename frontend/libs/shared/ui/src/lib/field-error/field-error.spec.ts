import { Component, provideZonelessChangeDetection } from '@angular/core';
import { render, screen } from '@testing-library/angular';

import { DescribedByError } from './described-by-error';
import { FieldError } from './field-error';

@Component({
  imports: [DescribedByError, FieldError],
  template: `
    <input aria-label="Name" [roomyDescribedByError]="nameError" />
    <roomy-field-error #nameError [show]="nameInvalid" message="A name is required." />
    <input aria-label="Location" [roomyDescribedByError]="locationError" />
    <roomy-field-error #locationError [show]="locationInvalid" message="A location is required." />
  `,
})
class HostComponent {
  nameInvalid = false;
  locationInvalid = false;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

function renderField(inputs: { show: boolean; message: string }) {
  return render(FieldError, {
    inputs,
    providers: [provideZonelessChangeDetection()],
  });
}

describe('FieldError', () => {
  it('renders nothing while the field is valid', async () => {
    await renderField({ show: false, message: 'A name is required.' });

    expect(screen.queryByText('A name is required.')).toBeNull();
  });

  it('shows the error message when the field is in error', async () => {
    await renderField({ show: true, message: 'A name is required.' });

    expect(screen.getByText('A name is required.')).toBeTruthy();
  });
});

describe('DescribedByError', () => {
  it('describes each invalid control by its own message', async () => {
    await renderHost({ nameInvalid: true, locationInvalid: true });

    const name = screen.getByRole('textbox', { name: 'Name', description: 'A name is required.' });
    const location = screen.getByRole('textbox', {
      name: 'Location',
      description: 'A location is required.',
    });
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(location.getAttribute('aria-invalid')).toBe('true');
  });

  it('leaves a control without an error alone', async () => {
    await renderHost({ nameInvalid: true });

    const location = screen.getByRole('textbox', { name: 'Location' });
    expect(location.hasAttribute('aria-describedby')).toBe(false);
    expect(location.hasAttribute('aria-invalid')).toBe(false);
  });

  it('drops the link once the error is gone', async () => {
    const { rerender } = await renderHost({ nameInvalid: true });

    await rerender({ componentProperties: { nameInvalid: false } });

    const name = screen.getByRole('textbox', { name: 'Name' });
    expect(name.hasAttribute('aria-describedby')).toBe(false);
    expect(name.hasAttribute('aria-invalid')).toBe(false);
  });
});
