import { HEROES, portrait } from './heroes.ts';
import type { Statistics } from './protocol.ts';
import { DIFFICULTIES } from './settings.ts';

/** "45 min" or "3 h 20 min". */
export function playedFor(seconds: number): string {
  const minutes = Math.round(seconds / 60);
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h ${minutes % 60} min`;
}

/** The hero of the most matches, or null before the first match. */
export function favorite(heroes: number[] | null): number | null {
  const most = Math.max(0, ...heroes ?? []);
  return most > 0 ? heroes!.indexOf(most) : null;
}

/** The names and values to show. */
export function describeStatistics(s: Statistics): [name: string, value: string][] {
  const ended = s.won + s.lost + s.drawn;
  const left = s.matches - ended;
  return [
    ['Matches', s.matches.toLocaleString()],
    ['Won', ended > 0 ? `${s.won.toLocaleString()} (${Math.round(100 * s.won / ended)}%)` : '0'],
    ['Lost', s.lost.toLocaleString()],
    ...(s.drawn > 0 ? [['Draws', s.drawn.toLocaleString()] as [string, string]] : []),
    ...(left > 0 ? [['Left early', left.toLocaleString()] as [string, string]] : []),
    ['Time played', playedFor(s.seconds)],
    ['Kills', s.kills.toLocaleString()],
    ['Deaths', s.deaths.toLocaleString()],
    ['Damage done', s.damage.toLocaleString()],
    ['Points in all', s.score.toLocaleString()],
    ...DIFFICULTIES.map((name, i): [string, string] => [`Best on ${name.toLowerCase()}`, s.best?.[i] ? s.best[i].toLocaleString() : '–']),
  ];
}

/** Fills the part of the account window with your statistics. */
export function showStatistics(statistics: Statistics | null): void {
  const root = document.querySelector<HTMLElement>('#statistics')!;
  root.hidden = !statistics;
  if (!statistics) return;
  if (statistics.matches === 0) {
    const text = document.createElement('p');
    text.textContent = 'Your statistics start with your next match.';
    return root.replaceChildren(text);
  }
  const list = document.createElement('dl');
  const add = (name: string, ...value: (string | Node)[]) => {
    const [box, term, text] = ['div', 'dt', 'dd'].map((tag) => document.createElement(tag)) as [HTMLElement, HTMLElement, HTMLElement];
    term.textContent = name;
    text.append(...value);
    box.append(term, text);
    list.append(box);
  };
  for (const [name, value] of describeStatistics(statistics)) add(name, value);
  const hero = favorite(statistics.heroes);
  if (hero !== null && HEROES[hero]) add('Favorite hero', portrait(hero), HEROES[hero].name);
  root.replaceChildren(list);
}
