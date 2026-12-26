import { Component, provideZonelessChangeDetection, signal } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { TileGroup } from './tile-group';
import type { TileOption } from './tile-option';

const munich: TileOption = { value: 'o1', label: 'Munich' };
const berlin: TileOption = { value: 'o2', label: 'Berlin' };
const hamburg: TileOption = { value: 'o3', label: 'Hamburg' };

@Component({
  imports: [TileGroup],
  template: `<button type="button">Before</button>
    <roomy-tile-group
      label="Office"
      [options]="options()"
      [value]="value()"
      [placeholder]="placeholder()"
      (selected)="choose($event)"
    />
    <button type="button">After</button>`,
})
class HostComponent {
  readonly options = signal<TileOption[]>([munich, berlin, hamburg]);
  readonly value = signal<string | null>(null);
  readonly placeholder = signal<string | null>(null);
  readonly chosen: string[] = [];

  choose(value: string): void {
    this.chosen.push(value);
    this.value.set(value);
  }
}

async function renderTiles(
  state: { value?: string | null; placeholder?: string; options?: TileOption[] } = {},
) {
  const user = userEvent.setup();
  const { fixture } = await render(HostComponent, {
    providers: [provideZonelessChangeDetection()],
  });
  const host = fixture.componentInstance;
  host.value.set(state.value ?? null);
  host.placeholder.set(state.placeholder ?? null);
  host.options.set(state.options ?? host.options());
  await fixture.whenStable();
  return { user, host, fixture };
}

const tile = (name: string) => screen.getByRole('radio', { name });
const dropdown = () => screen.getByRole<HTMLSelectElement>('combobox', { name: 'Office' });
const shownInDropdown = () => dropdown().selectedOptions.item(0);

function checkedTiles(): string[] {
  return screen
    .getAllByRole('radio')
    .filter((radio) => radio.getAttribute('aria-checked') === 'true')
    .map((radio) => radio.textContent.trim());
}

describe('TileGroup', () => {
  describe('as tiles', () => {
    it('is a radio group named by its visible label, with a radio per option', async () => {
      await renderTiles();

      const group = screen.getByRole('radiogroup', { name: 'Office' });
      const label = screen.getByText('Office');
      expect(group.getAttribute('aria-labelledby')).toBe(label.id);
      expect(label.getAttribute('aria-hidden')).toBeNull();
      expect(screen.getAllByRole('radio').map((radio) => radio.textContent.trim())).toEqual([
        'Munich',
        'Berlin',
        'Hamburg',
      ]);
    });

    it('checks no tile while nothing is chosen', async () => {
      await renderTiles();

      expect(checkedTiles()).toEqual([]);
    });

    it('checks only the tile matching the value', async () => {
      await renderTiles({ value: 'o2' });

      expect(checkedTiles()).toEqual(['Berlin']);
    });

    it('chooses a clicked tile', async () => {
      const { user, host } = await renderTiles();

      await user.click(tile('Munich'));

      expect(host.chosen).toEqual(['o1']);
      expect(checkedTiles()).toEqual(['Munich']);
    });

    it.each([
      ['{ArrowRight}', 'Hamburg'],
      ['{ArrowDown}', 'Hamburg'],
      ['{ArrowLeft}', 'Munich'],
      ['{ArrowUp}', 'Munich'],
    ])('moves the focus and the choice with %s', async (key, expected) => {
      const { user } = await renderTiles({ value: 'o2' });

      tile('Berlin').focus();
      await user.keyboard(key);

      expect(document.activeElement).toBe(tile(expected));
      expect(checkedTiles()).toEqual([expected]);
    });

    it('moves around the ends', async () => {
      const { user, host } = await renderTiles({ value: 'o1' });

      tile('Munich').focus();
      await user.keyboard('{ArrowLeft}{ArrowRight}');

      expect(host.chosen).toEqual(['o3', 'o1']);
      expect(document.activeElement).toBe(tile('Munich'));
    });

    it('is entered and left with a single Tab, at the chosen tile', async () => {
      const { user } = await renderTiles({ value: 'o2' });

      screen.getByRole('button', { name: 'Before' }).focus();
      await user.tab();
      expect(document.activeElement).toBe(tile('Berlin'));

      dropdown().hidden = true;
      await user.tab();
      expect(document.activeElement).toBe(screen.getByRole('button', { name: 'After' }));
    });

    it('is entered at the first tile while nothing is chosen, without choosing it', async () => {
      const { user, host } = await renderTiles();

      screen.getByRole('button', { name: 'Before' }).focus();
      await user.tab();

      expect(document.activeElement).toBe(tile('Munich'));
      expect(host.chosen).toEqual([]);
    });
  });

  describe('as a dropdown for small screens', () => {
    it('offers the same options and shows the same choice as the tiles', async () => {
      const { user, host } = await renderTiles();

      await user.selectOptions(dropdown(), 'o2');

      expect(host.chosen).toEqual(['o2']);
      expect(checkedTiles()).toEqual(['Berlin']);
      expect(shownInDropdown()?.textContent.trim()).toBe('Berlin');
    });

    it('shows an empty entry, not the first option, while nothing is chosen', async () => {
      await renderTiles();

      expect(shownInDropdown()?.textContent.trim()).toBe('');
      expect(shownInDropdown()?.disabled).toBe(true);
    });

    it('shows the placeholder, which cannot be chosen, while nothing is chosen', async () => {
      await renderTiles({ placeholder: 'Select an office' });

      expect(shownInDropdown()?.textContent.trim()).toBe('Select an office');
      expect(shownInDropdown()?.disabled).toBe(true);
    });

    it('drops the placeholder once there is a choice and shows it again after a reset', async () => {
      const { host, fixture } = await renderTiles({ value: 'o2', placeholder: 'Select an office' });
      expect(shownInDropdown()?.textContent.trim()).toBe('Berlin');
      expect(screen.queryByRole('option', { name: 'Select an office' })).toBeNull();

      host.value.set(null);
      await fixture.whenStable();

      expect(shownInDropdown()?.textContent.trim()).toBe('Select an office');
    });

    it('treats a value that is none of the options as no choice', async () => {
      await renderTiles({ value: 'gone' });

      expect(checkedTiles()).toEqual([]);
      expect(shownInDropdown()?.textContent.trim()).toBe('');
    });

    it('treats an option whose value is the empty string as a choice', async () => {
      await renderTiles({ value: '', options: [{ value: '', label: 'All rooms' }, munich] });

      expect(checkedTiles()).toEqual(['All rooms']);
      expect(shownInDropdown()?.textContent.trim()).toBe('All rooms');
    });
  });
});
