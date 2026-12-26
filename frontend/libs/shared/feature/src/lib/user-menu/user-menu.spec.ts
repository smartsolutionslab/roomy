import { computed, provideZonelessChangeDetection, signal } from '@angular/core';
import { CurrentUser, SessionService } from '@roomy/shared-data-access';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importSharedTestTransloco } from '../../testing/transloco';

import { UserMenu } from './user-menu';

async function renderMenu(
  user: CurrentUser | null = { name: 'Ada Lovelace', roles: ['employee'] },
) {
  const currentUser = signal(user);
  return render(UserMenu, {
    imports: [importSharedTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      {
        provide: SessionService,
        useValue: {
          currentUser,
          isAdministrator: computed(() => currentUser()?.roles.includes('administrator') ?? false),
        } as unknown as SessionService,
      },
    ],
  });
}

describe('UserMenu', () => {
  it('shows the account avatar and keeps the menu closed until activated', async () => {
    await renderMenu();

    expect(screen.getByRole('button', { name: 'Account menu' })).toBeTruthy();
    expect(screen.getByText('AL')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull();
  });

  it('reveals the user name, role, and a sign-out action when opened', async () => {
    await renderMenu();

    await userEvent.click(screen.getByRole('button', { name: 'Account menu' }));

    expect(screen.getByText('Ada Lovelace')).toBeTruthy();
    expect(screen.getByText('Employee')).toBeTruthy();
    const signOut = screen.getByRole('button', { name: 'Sign out' });
    expect((signOut.closest('form') as HTMLFormElement).getAttribute('action')).toBe('/bff/logout');
  });

  it('marks administrators with an Administrator role badge', async () => {
    await renderMenu({ name: 'Ada Lovelace', roles: ['employee', 'administrator'] });

    await userEvent.click(screen.getByRole('button', { name: 'Account menu' }));

    expect(screen.getByText('Administrator')).toBeTruthy();
  });

  it('renders nothing when there is no signed-in user', async () => {
    await renderMenu(null);

    expect(screen.queryByRole('button', { name: 'Account menu' })).toBeNull();
  });

  describe('as a disclosure', () => {
    const trigger = () => screen.getByRole('button', { name: 'Account menu' });
    const signOut = () => screen.queryByRole('button', { name: 'Sign out' });

    afterEach(() => vi.restoreAllMocks());

    async function renderOpenMenuBeside(outside: HTMLElement) {
      document.body.append(outside);
      await renderMenu();
      await userEvent.click(trigger());
      signOut()?.focus();
    }

    it('names the panel it controls and announces no menu', async () => {
      await renderMenu();
      expect(trigger().getAttribute('aria-expanded')).toBe('false');

      await userEvent.click(trigger());

      expect(trigger().hasAttribute('aria-haspopup')).toBe(false);
      expect(trigger().getAttribute('aria-expanded')).toBe('true');
      const panel = document.getElementById(trigger().getAttribute('aria-controls') ?? '');
      expect(panel?.contains(signOut())).toBe(true);
    });

    it('closes on Escape and returns the focus to its button', async () => {
      await renderMenu();
      await userEvent.click(trigger());
      signOut()?.focus();

      await userEvent.keyboard('{Escape}');

      expect(signOut()).toBeNull();
      expect(document.activeElement).toBe(trigger());
    });

    it.each([
      { target: 'plain text', tabIndex: undefined },
      { target: 'a container that only scripts can focus', tabIndex: -1 },
    ])('closes on a click on $target and returns the focus', async ({ tabIndex }) => {
      const outside = document.createElement('p');
      if (tabIndex !== undefined) outside.tabIndex = tabIndex;
      await renderOpenMenuBeside(outside);

      await userEvent.click(outside);

      expect(signOut()).toBeNull();
      expect(document.activeElement).toBe(trigger());
      outside.remove();
    });

    it('closes on a click on another control and leaves the focus there', async () => {
      const outside = document.createElement('input');
      await renderOpenMenuBeside(outside);

      await userEvent.click(outside);

      expect(signOut()).toBeNull();
      expect(document.activeElement).toBe(outside);
      outside.remove();
    });

    it('stays open on a click inside the panel', async () => {
      await renderMenu();
      await userEvent.click(trigger());

      await userEvent.click(screen.getByText('Ada Lovelace'));

      expect(signOut()).toBeTruthy();
    });

    it('listens to the document only while it is open', async () => {
      const activeListeners = new Set<string>();
      const add = document.addEventListener.bind(document);
      vi.spyOn(document, 'addEventListener').mockImplementation(
        (type: string, listener: EventListenerOrEventListenerObject, options?: unknown) => {
          const listenerOptions = options as AddEventListenerOptions | undefined;
          activeListeners.add(type);
          listenerOptions?.signal?.addEventListener('abort', () => activeListeners.delete(type));
          add(type, listener, listenerOptions);
        },
      );
      const { fixture } = await renderMenu();
      const menuListeners = () =>
        [...activeListeners].filter((type) => type === 'click' || type.startsWith('keydown'));
      expect(menuListeners()).toEqual([]);

      await userEvent.click(trigger());
      expect(menuListeners().sort()).toEqual(['click', 'keydown']);

      await userEvent.click(trigger());
      expect(menuListeners()).toEqual([]);

      await userEvent.click(trigger());
      fixture.destroy();
      expect(menuListeners()).toEqual([]);
    });
  });
});
