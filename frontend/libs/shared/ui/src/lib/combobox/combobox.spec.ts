import { Component, provideZonelessChangeDetection, signal } from '@angular/core';
import { fireEvent, render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import type { SelectOption } from '../select/select-option';

import { Combobox } from './combobox';

const ada: SelectOption = { value: 'e1', label: 'Ada' };
const grace: SelectOption = { value: 'e2', label: 'Grace' };
const hannah: SelectOption = { value: 'e3', label: 'Hannah' };

@Component({
  imports: [Combobox],
  template: `<roomy-combobox
    label="Employee"
    placeholder="Search by name"
    noResultsText="No matches"
    searchingText="Searching…"
    [options]="options()"
    [loading]="loading()"
    [hasMore]="hasMore()"
    [resultsText]="'Listed: ' + options().length"
    (moreRequested)="moreRequests = moreRequests + 1"
    [(text)]="text"
    (searched)="searched.push($event)"
    (selected)="chosen.push($event)"
  />`,
})
class HostComponent {
  readonly options = signal<SelectOption[]>([ada, grace, hannah]);
  readonly loading = signal(false);
  readonly hasMore = signal(false);
  readonly text = signal('');
  readonly searched: string[] = [];
  readonly chosen: string[] = [];
  moreRequests = 0;
}

async function renderCombobox(
  state: { options?: SelectOption[]; loading?: boolean; text?: string } = {},
) {
  const user = userEvent.setup();
  const { fixture } = await render(HostComponent, {
    providers: [provideZonelessChangeDetection()],
  });
  const host = fixture.componentInstance;
  host.options.set(state.options ?? host.options());
  host.loading.set(state.loading ?? false);
  host.text.set(state.text ?? '');
  await fixture.whenStable();
  return { user, host, fixture };
}

const field = () => screen.getByRole<HTMLInputElement>('combobox', { name: 'Employee' });
const status = () => screen.getByRole('status').textContent.trim();

function activeOption(): string | null {
  const id = field().getAttribute('aria-activedescendant');
  const active = id === null ? null : document.getElementById(id);
  expect(screen.queryByRole('option', { selected: true })).toBe(active);
  return active?.textContent.trim() ?? null;
}

describe('Combobox', () => {
  const scrolledIntoView: (string | undefined)[] = [];

  beforeEach(() => {
    scrolledIntoView.length = 0;
    // jsdom has no layout and does not implement scrolling.
    Element.prototype.scrollIntoView = function (this: Element) {
      scrolledIntoView.push(this.textContent.trim());
    };
  });

  it('renders a labelled combobox with the listbox closed', async () => {
    await renderCombobox();

    expect(field()).toBeTruthy();
    expect(screen.queryByRole('listbox')).toBeNull();
  });

  it('opens and emits the typed query', async () => {
    const { user, host } = await renderCombobox();

    await user.type(field(), 'ada');

    expect(host.searched).toEqual(['a', 'ad', 'ada']);
    expect(screen.getByRole('listbox')).toBeTruthy();
    expect(screen.getByRole('option', { name: 'Ada' })).toBeTruthy();
  });

  it('selects an option on click, filling the input and closing the list', async () => {
    const { user, host } = await renderCombobox();

    await user.type(field(), 'a');
    await user.click(screen.getByRole('option', { name: 'Ada' }));

    expect(host.chosen).toEqual(['e1']);
    expect(field().value).toBe('Ada');
    expect(screen.queryByRole('listbox')).toBeNull();
  });

  it('closes the list on Escape', async () => {
    const { user } = await renderCombobox();

    await user.type(field(), 'a');
    expect(screen.getByRole('listbox')).toBeTruthy();

    await user.keyboard('{Escape}');

    expect(screen.queryByRole('listbox')).toBeNull();
  });

  describe('keyboard', () => {
    it.each([
      ['{ArrowDown}', 'Ada'],
      ['{ArrowDown}{ArrowDown}', 'Grace'],
      ['{ArrowDown}{ArrowDown}{ArrowUp}', 'Ada'],
      ['{ArrowUp}', 'Hannah'],
      ['{End}', 'Hannah'],
      ['{End}{ArrowDown}', 'Ada'],
      ['{End}{Home}', 'Ada'],
    ])(
      'after %s the active option is %s, scrolled into view and picked by Enter',
      async (keys, name) => {
        const { user, host } = await renderCombobox();

        await user.click(field());
        await user.keyboard(keys);

        expect(activeOption()).toBe(name);
        expect(scrolledIntoView.at(-1)).toBe(name);

        await user.keyboard('{Enter}');

        expect(host.text()).toBe(name);
      },
    );

    it('opens a closed list with an arrow key and scrolls to the active option', async () => {
      const { user } = await renderCombobox();

      await user.click(field());
      await user.keyboard('{Escape}{ArrowUp}');

      expect(activeOption()).toBe('Hannah');
      expect(scrolledIntoView.at(-1)).toBe('Hannah');
    });

    it('leaves Home and End to the text while the list is closed', async () => {
      const { user } = await renderCombobox({ text: 'Ada' });

      await user.click(field());
      await user.keyboard('{Escape}{Home}{End}');

      expect(screen.queryByRole('listbox')).toBeNull();
      expect(activeOption()).toBeNull();
    });
  });

  describe('pointer', () => {
    it('makes the option under the pointer the active one, which Enter picks', async () => {
      const { user, host } = await renderCombobox();

      await user.click(field());
      await user.keyboard('{ArrowDown}');
      await user.hover(screen.getByRole('option', { name: 'Grace' }));

      expect(activeOption()).toBe('Grace');

      await user.keyboard('{Enter}');

      expect(host.chosen).toEqual(['e2']);
    });

    it('does not scroll the list under the pointer', async () => {
      const { user } = await renderCombobox();

      await user.click(field());
      await user.hover(screen.getByRole('option', { name: 'Grace' }));

      expect(activeOption()).toBe('Grace');
      expect(scrolledIntoView).toEqual([]);
    });
  });

  describe('when the options are swapped', () => {
    it('keeps the active option if it is still there', async () => {
      const { user, host, fixture } = await renderCombobox();
      await user.click(field());
      await user.keyboard('{ArrowDown}{ArrowDown}');

      host.options.set([hannah, { ...grace }]);
      await fixture.whenStable();

      expect(activeOption()).toBe('Grace');

      await user.keyboard('{ArrowUp}');

      expect(activeOption()).toBe('Hannah');
    });

    it('has no active option, and Enter picks nothing, if it is gone', async () => {
      const { user, host, fixture } = await renderCombobox();
      await user.click(field());
      await user.keyboard('{ArrowDown}{ArrowDown}');

      host.options.set([hannah, ada]);
      await fixture.whenStable();

      expect(activeOption()).toBeNull();
      await user.keyboard('{Enter}');
      expect(host.chosen).toEqual([]);

      await user.keyboard('{ArrowDown}');
      expect(activeOption()).toBe('Hannah');
    });
  });

  describe('further options', () => {
    // jsdom has no layout: a list of 1000 pixels of which 200 are visible.
    function scrollListTo(position: number): HTMLElement {
      const listbox = screen.getByRole('listbox');
      Object.defineProperty(listbox, 'scrollHeight', { value: 1000, configurable: true });
      Object.defineProperty(listbox, 'clientHeight', { value: 200, configurable: true });
      listbox.scrollTop = position;
      fireEvent.scroll(listbox);
      return listbox;
    }

    it('are requested once the list is scrolled near its end', async () => {
      const { user, host } = await renderCombobox();
      host.hasMore.set(true);
      await user.click(field());

      scrollListTo(300);
      expect(host.moreRequests).toBe(0);

      scrollListTo(700);
      expect(host.moreRequests).toBe(1);
    });

    it.each([
      ['there are none', { hasMore: false, loading: false }],
      ['options are being loaded', { hasMore: true, loading: true }],
    ])('are not requested while %s', async (_reason, state) => {
      const { user, host, fixture } = await renderCombobox();
      host.hasMore.set(state.hasMore);
      host.loading.set(state.loading);
      await fixture.whenStable();
      await user.click(field());

      scrollListTo(800);

      expect(host.moreRequests).toBe(0);
    });

    it('are out of the way for a new query, whose best match is at the top', async () => {
      const { user } = await renderCombobox();
      await user.click(field());
      const listbox = scrollListTo(800);

      await user.type(field(), 'a');

      expect(listbox.scrollTop).toBe(0);
    });
  });

  describe('status', () => {
    it('shows and announces the no-results text when a query matches nothing', async () => {
      const { user } = await renderCombobox({ options: [] });
      const liveRegion = screen.getByRole('status');
      expect(status()).toBe('');

      await user.type(field(), 'zzz');

      expect(status()).toBe('No matches');
      expect(screen.getByRole('status')).toBe(liveRegion);
    });

    it('shows and announces a running search, also next to the previous results', async () => {
      const { user, host, fixture } = await renderCombobox();
      await user.type(field(), 'ad');
      expect(status()).toBe('Listed: 3');

      host.loading.set(true);
      await fixture.whenStable();

      expect(status()).toBe('Searching…');
      expect(screen.getByRole('option', { name: 'Ada' })).toBeTruthy();

      host.options.set([]);
      await fixture.whenStable();
      expect(status()).toBe('Searching…');

      host.loading.set(false);
      await fixture.whenStable();
      expect(status()).toBe('No matches');
    });

    it('announces how many options are listed whenever that changes', async () => {
      const { user, host, fixture } = await renderCombobox();
      expect(status()).toBe('');

      await user.click(field());
      expect(status()).toBe('Listed: 3');

      host.options.set([hannah]);
      await fixture.whenStable();
      expect(status()).toBe('Listed: 1');

      await user.keyboard('{Escape}');
      expect(status()).toBe('');
    });

    it('says nothing about a search while the field is not in use', async () => {
      await renderCombobox({ loading: true });

      expect(status()).toBe('');
    });
  });

  describe('text', () => {
    it('can be preset', async () => {
      await renderCombobox({ text: 'Grace' });

      expect(field().value).toBe('Grace');
      expect(screen.queryByRole('listbox')).toBeNull();
    });

    it('can be read and cleared by the caller, without starting a search', async () => {
      const { user, host, fixture } = await renderCombobox();
      await user.type(field(), 'a');
      expect(host.text()).toBe('a');
      await user.click(screen.getByRole('option', { name: 'Ada' }));
      expect(host.text()).toBe('Ada');

      host.text.set('');
      await fixture.whenStable();

      expect(field().value).toBe('');
      expect(host.searched).toEqual(['a']);
    });
  });
});
