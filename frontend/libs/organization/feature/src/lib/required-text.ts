import { Validators } from '@angular/forms';

// The backend trims names and rejects blank ones, so spaces alone do not count as a value.
export const requiredText = [Validators.required, Validators.pattern(/\S/)];
