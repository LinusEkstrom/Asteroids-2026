import type { AccountAnswer, AccountSettings, Statistics } from './protocol.ts';

/** Where the browser keeps what an account also remembers. Each tab has its own name, hero and settings on top of that. */
export const KEYS = { name: 'asteroids.name', settings: 'asteroids.settings', hero: 'asteroids.hero', newGame: 'asteroids.newGame', sound: 'asteroids.sound' } as const;

export const PROVIDERS: Record<string, string> = { google: 'Google', facebook: 'Facebook' };
/** Moving a slider makes many changes, so they are sent together. */
const SEND_AFTER_MS = 800;
/** The game can be played without an account, so don't wait long for it. */
const PATIENCE_MS = 4000;

let logins: string[] = [];
let provider: string | null = null;
let statistics: Statistics | null = null;
let waiting: AccountSettings = {};
let timer = 0;

type Store = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>;

function readJson(store: Store, key: string): Record<string, unknown> {
  try {
    const saved: unknown = JSON.parse(store.getItem(key) ?? '{}');
    return saved && typeof saved === 'object' ? saved as Record<string, unknown> : {};
  } catch {
    return {};
  }
}

/** What this tab and browser remember. */
export function readBrowser(local: Store, tab: Store): AccountSettings {
  const found: AccountSettings = {};
  const [name, hero] = [KEYS.name, KEYS.hero].map((key) => tab.getItem(key) ?? local.getItem(key));
  if (name) found.name = name;
  if (hero && Number.isInteger(Number(hero))) found.hero = Number(hero);
  const { color, help } = readJson(tab.getItem(KEYS.settings) ? tab : local, KEYS.settings);
  if (typeof color === 'number') found.color = color;
  if (typeof help === 'number') found.help = help;
  // The server leaves out whatever makes no sense.
  if (local.getItem(KEYS.newGame)) found.newGame = readJson(local, KEYS.newGame) as unknown as NonNullable<AccountSettings['newGame']>;
  if (local.getItem(KEYS.sound)) found.sound = soundOf(readJson(local, KEYS.sound) as unknown as NonNullable<AccountSettings['sound']>);
  return found;
}

/** Puts the settings of an account into this browser. Right after logging in they also replace those of the tab. */
export function writeBrowser(settings: AccountSettings, local: Store, tab: Store, justLoggedIn: boolean): void {
  const { name, hero, color, help, newGame, sound } = settings;
  if (name != null) local.setItem(KEYS.name, name);
  if (hero != null) local.setItem(KEYS.hero, String(hero));
  const old = { ...readJson(local, KEYS.settings), ...(justLoggedIn ? readJson(tab, KEYS.settings) : {}) };
  local.setItem(KEYS.settings, JSON.stringify({ ...old, ...(color != null && { color }), ...(help != null && { help }) }));
  if (newGame) local.setItem(KEYS.newGame, JSON.stringify(newGame));
  // Whether the sound is off depends on where you sit, so that stays with the browser.
  if (sound) local.setItem(KEYS.sound, JSON.stringify({ ...readJson(local, KEYS.sound), ...sound }));
  if (!justLoggedIn) return;
  tab.removeItem(KEYS.settings);
  if (name != null) tab.removeItem(KEYS.name);
  if (hero != null) tab.removeItem(KEYS.hero);
}

/** What the browser has and the account doesn't. */
export function missingFrom(account: AccountSettings, browser: AccountSettings): AccountSettings {
  return Object.fromEntries(Object.entries(browser).filter(([key]) => account[key as keyof AccountSettings] == null));
}

/** The part of the sound settings that an account keeps. */
export const soundOf = ({ music, effects, track }: NonNullable<AccountSettings['sound']>) => ({ music, effects, track });

/** How a login went, from the address that the server sent us back to, and that address without it. */
export function readReturn(search: string): { result: string | null; search: string } {
  const query = new URLSearchParams(search);
  const result = query.get('login');
  query.delete('login');
  const rest = query.toString();
  return { result, search: rest && `?${rest}` };
}

/** Finds out who is logged in and fetches their settings. Has to be done before anything reads them.
 * Returns something to tell the player, or nothing. */
export async function loadAccount(): Promise<string> {
  const { result, search } = readReturn(location.search);
  // Facebook also leaves something after a #.
  if (result) history.replaceState(null, '', location.pathname + search);
  try {
    const answer = await fetchAccount();
    if (answer) {
      if (answer.settings) {
        const justLoggedIn = result === 'done';
        const missing = justLoggedIn ? missingFrom(answer.settings, readBrowser(localStorage, sessionStorage)) : {};
        writeBrowser(answer.settings, localStorage, sessionStorage, justLoggedIn);
        if (Object.keys(missing).length > 0) remember(missing);
      }
    }
  } catch { /* Then play without it. */ }
  addEventListener('pagehide', sendNow);
  return result === 'failed' || result === 'done' && !provider ? 'Logging in didn’t work. Try again, or play without an account.' : '';
}

async function fetchAccount(): Promise<AccountAnswer | null> {
  const response = await fetch('/account', { signal: AbortSignal.timeout(PATIENCE_MS) });
  if (!response.ok) return null;
  const answer = await response.json() as AccountAnswer;
  ({ logins, provider, statistics } = answer);
  return answer;
}

/** Saves a change to the account too, if there is one. */
export function remember(change: AccountSettings): void {
  if (!provider) return;
  waiting = { ...waiting, ...change };
  clearTimeout(timer);
  timer = setTimeout(sendNow, SEND_AFTER_MS);
}

function sendNow(): void {
  clearTimeout(timer);
  if (Object.keys(waiting).length === 0) return;
  void post('settings', waiting);
  waiting = {};
}

async function post(path: string, body: object = {}): Promise<boolean> {
  try {
    // Keepalive lets it finish when the page is closed.
    return (await fetch(`/account/${path}`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body), keepalive: true })).ok;
  } catch {
    return false;
  }
}

/** The buttons that open the account window, on the start screen and under "Game", and the window itself.
 * @param show Fills in the statistics, or takes them away when nobody is logged in.
 * @param loggedOut Gets called when the game should go on without the account. */
export function addAccount(show: (statistics: Statistics | null) => void, loggedOut: () => void): void {
  const dialog = document.querySelector<HTMLDialogElement>('#account')!;
  const problem = document.querySelector<HTMLElement>('#account-problem')!;
  const remove = document.querySelector<HTMLButtonElement>('#account-delete')!;
  const openers = document.querySelectorAll<HTMLButtonElement>('.account-button');
  let sure = false;

  const update = () => {
    openers.forEach((button) => {
      button.hidden = !provider && logins.length === 0;
      button.textContent = provider ? `Logged in with ${PROVIDERS[provider]}: see your statistics` : 'Log in to keep your settings and statistics';
    });
    document.querySelector('#account-title')!.textContent = provider ? `Logged in with ${PROVIDERS[provider]}` : 'Log in';
    document.querySelector<HTMLElement>('#account-out')!.hidden = provider !== null;
    document.querySelector<HTMLElement>('#account-in')!.hidden = provider === null;
    for (const name of Object.keys(PROVIDERS)) document.querySelector<HTMLElement>(`#login-${name}`)!.hidden = !logins.includes(name);
    document.querySelector<HTMLElement>('#account-leaves')!.hidden = !document.body.classList.contains('playing');
    show(statistics);
    problem.textContent = '';
    sure = false;
    remove.textContent = 'Delete my account';
  };
  const end = async (path: string) => {
    if (path === 'logout') sendNow();
    waiting = {};
    if (await post(path)) {
      provider = null;
      statistics = null;
      loggedOut();
      dialog.close();
      update();
    } else problem.textContent = 'It didn’t work. Try again.';
  };

  openers.forEach((button) => {
    button.onclick = () => {
      button.blur();
      update();
      dialog.showModal();
      // Matches may have ended since the page was opened.
      if (provider) void fetchAccount().then(update, () => {});
    };
  });
  for (const name of Object.keys(PROVIDERS)) {
    document.querySelector<HTMLButtonElement>(`#login-${name}`)!.onclick = () => {
      const game = new URLSearchParams(location.search).get('game');
      location.href = `/login/${name}${game ? `?game=${encodeURIComponent(game)}` : ''}`;
    };
  }
  document.querySelector<HTMLButtonElement>('#account-logout')!.onclick = () => void end('logout');
  remove.onclick = () => {
    if (sure) return void end('delete');
    sure = true;
    remove.textContent = 'Click again to delete it';
  };
  document.querySelector<HTMLButtonElement>('#account-close')!.onclick = () => dialog.close();
  update();
}
