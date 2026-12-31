import { HEROES, portrait } from './heroes.ts';
import type { HeroTotals, Statistics } from './protocol.ts';
import { LEVELS, savedNumber } from './settings.ts';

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

/** One hero in a comparison: averages for each match, except for best and matches. won is a share from 0 to 1, or null before a match has ended. */
export interface HeroRow { hero: number; matches: number; won: number | null; best: number; score: number; kills: number; deaths: number; damage: number; baseDamage: number; rocks: number; monsters: number; coins: number }

/** Adds up all totals of each hero, whatever the difficulty, and puts the best average score first. */
export function compare(totals: HeroTotals[]): HeroRow[] {
  return [...new Set(totals.map((t) => t.hero))].map((hero) => {
    const own = totals.filter((t) => t.hero === hero);
    const sum = (key: Exclude<keyof HeroTotals, 'computer'>) => own.reduce((all, t) => all + t[key], 0);
    const matches = sum('matches');
    const each = (key: Exclude<keyof HeroTotals, 'computer'>) => sum(key) / Math.max(1, matches);
    const ended = sum('won') + sum('lost') + sum('drawn');
    return {
      hero, matches, won: ended > 0 ? sum('won') / ended : null, best: Math.max(...own.map((t) => t.best)), score: each('score'), kills: each('kills'), deaths: each('deaths'),
      damage: each('damage'), baseDamage: each('baseDamage'), rocks: each('rocks'), monsters: each('monsters'), coins: each('coins'),
    };
  }).sort((a, b) => b.score - a.score || a.hero - b.hero);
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
    ...LEVELS.map((level): [string, string] => [`Best on level ${level}`, s.best?.[savedNumber(level)] ? s.best[savedNumber(level)]!.toLocaleString() : '–']),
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
