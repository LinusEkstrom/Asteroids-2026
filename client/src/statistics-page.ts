import { HEROES, portrait } from './heroes.ts';
import type { AccountAnswer, HeroTotals, PlayedMatch } from './protocol.ts';
import { LEVELS, levelOf } from './settings.ts';
import { compare, describeStatistics, type HeroRow, playedFor } from './statistics.ts';

/** With fewer matches than this, a few good or bad ones decide the average. */
const ENOUGH = 20;
const OUTCOMES = ['Won', 'Lost', 'Draw', 'Left early'];
const $ = (id: string) => document.querySelector<HTMLElement>(`#${id}`)!;

function element(tag: string, ...content: (string | Node)[]): HTMLElement {
  const made = document.createElement(tag);
  made.append(...content);
  return made;
}

function table(head: string[], rows: HTMLElement[][], bars: string[] = []): HTMLElement {
  const cells = head.map((text) => {
    const cell = element('th', text);
    cell.setAttribute('scope', 'col');
    if (bars.includes(text)) cell.className = 'bar';
    return cell;
  });
  return element('table', element('thead', element('tr', ...cells)), element('tbody', ...rows.map((row) => element('tr', ...row))));
}

function heroCell(hero: number): HTMLElement {
  // A narrow page only has room for the word that tells who it is.
  const words = (HEROES[hero]?.name ?? '?').split(' ').map((word) => {
    const part = element('span', word);
    part.className = word === 'Uncle' ? 'full' : '';
    return part;
  });
  if (words.length > 1 && !words[0]!.className) words[1]!.className = 'full';
  const cell = element('th', ...(HEROES[hero] ? [portrait(hero)] : []), ...words.flatMap((word, i) => i > 0 ? [' ', word] : [word]));
  cell.setAttribute('scope', 'row');
  return cell;
}

/** A number with a bar below it. @param share From 0 to 1. @param half Marks the middle. */
function bar(text: string, share: number, half = false): HTMLElement {
  const fill = document.createElement('i');
  fill.style.width = `${100 * share}%`;
  const track = element('div', fill);
  track.className = half ? 'track half' : 'track';
  const cell = element('td', text, track);
  cell.className = 'bar';
  return cell;
}

const whole = (value: number) => Math.round(value).toLocaleString();
const part = (value: number) => value.toLocaleString(undefined, { maximumFractionDigits: 1 });

function heroTable(rows: HeroRow[]): HTMLElement {
  const most = Math.max(1, ...rows.map((r) => r.score));
  return table(['Hero', 'Average score', 'Won', 'Best score', 'Kills', 'Deaths', 'Damage', 'To bases', 'Rocks', 'Monsters', 'Coins', 'Matches'], rows.map((r) => [
    heroCell(r.hero), bar(whole(r.score), r.score / most), r.won === null ? element('td', '–') : bar(`${Math.round(100 * r.won)}%`, r.won, true),
    ...[whole(r.best), part(r.kills), part(r.deaths), whole(r.damage), whole(r.baseDamage), part(r.rocks), part(r.monsters), whole(r.coins), whole(r.matches)].map((text) => element('td', text)),
  ]), ['Average score', 'Won']);
}

/** Buttons of which one is pressed. */
function choices(root: HTMLElement, names: string[], chosen: () => number, choose: (index: number) => void): () => void {
  const buttons = names.map((name, i) => {
    const button = element('button', name) as HTMLButtonElement;
    button.type = 'button';
    button.onclick = () => choose(i);
    return button;
  });
  root.append(...buttons);
  return () => buttons.forEach((button, i) => button.setAttribute('aria-pressed', String(i === chosen())));
}

function showHeroes(all: HeroTotals[]): void {
  // Players first, unless only computer ships have finished a match so far.
  let who = all.length > 0 && all.every((t) => t.computer) ? 1 : 0;
  let level = 0;
  const update = () => {
    marks.forEach((mark) => mark());
    const rows = compare(all.filter((t) => t.computer === (who === 1) && (level === 0 || levelOf(t.difficulty) === level)));
    $('heroes').replaceChildren(rows.length > 0 ? heroTable(rows) : element('p', 'No matches here yet.'));
    $('heroes-note').textContent = rows.length === 0 ? '' : `Everything except the best score and the matches is an average for each match. The line in the middle of Won is at 50%.${
      rows.some((r) => r.matches < ENOUGH) ? ` Heroes with fewer than ${ENOUGH} matches say little yet: luck still decides a lot.` : ''}`;
  };
  const marks = [
    choices($('who'), ['Players', 'Computer ships'], () => who, (i) => { who = i; update(); }),
    choices($('level'), ['All levels', ...LEVELS.map(String)], () => level, (i) => { level = i; update(); }),
  ];
  update();
}

function recentTable(matches: PlayedMatch[]): HTMLElement {
  return table(['Hero', 'When', 'Result', 'Level', 'Score', 'Kills', 'Deaths', 'Damage', 'Rocks', 'Monsters', 'Coins', 'Time'], matches.map(({ when, result: r }) => [
    heroCell(r.hero), ...[new Date(when).toLocaleString(undefined, { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' }), OUTCOMES[r.outcome] ?? '', String(levelOf(r.difficulty)),
      whole(r.score), whole(r.kills), whole(r.deaths), whole(r.damage), whole(r.rocks), whole(r.monsters), whole(r.coins), playedFor(r.seconds)].map((text) => element('td', text)),
  ]));
}

function showOwn({ logins, statistics }: AccountAnswer): void {
  $('own').hidden = !statistics;
  $('own-out').hidden = statistics !== null || logins.length === 0;
  if (!statistics) return;
  $('own-totals').replaceChildren(element('dl', ...describeStatistics(statistics).map(([name, value]) => element('div', element('dt', name), element('dd', value)))));
  const none = () => element('p', 'This starts with your next match.');
  const rows = compare(statistics.byHero ?? []);
  $('own-heroes').replaceChildren(rows.length > 0 ? heroTable(rows) : none());
  const missing = statistics.matches - rows.reduce((sum, r) => sum + r.matches, 0);
  $('own-note').textContent = rows.length > 0 && missing > 0 ? `Your first ${missing === 1 ? 'match is' : `${missing} matches are`} only in the totals above, because the game didn’t save these details then.` : '';
  $('recent').replaceChildren(statistics.recent?.length ? recentTable(statistics.recent) : none());
}

async function load<T>(path: string): Promise<T | null> {
  try {
    const response = await fetch(path);
    return response.ok ? await response.json() as T : null;
  } catch {
    return null;
  }
}

const [heroes, account] = await Promise.all([load<HeroTotals[]>('/heroes'), load<AccountAnswer>('/account')]);
if (heroes) showHeroes(heroes);
else $('heroes').textContent = 'Can’t reach the server. Reload the page to try again.';
if (account) showOwn(account);
