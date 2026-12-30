import { PROVIDERS } from './account.ts';
import { HEROES, namedPortrait } from './heroes.ts';
import type { HighScore } from './protocol.ts';
import { DIFFICULTIES } from './settings.ts';
import { COLORS } from './ships.ts';

/** The best scores on this server, or none when they can't be fetched. */
export async function fetchScores(): Promise<HighScore[]> {
  try {
    const response = await fetch('/highscores');
    return response.ok ? await response.json() : [];
  } catch {
    return [];
  }
}

export interface Run { game: string; match: number; ship: number }

/** The scores of one difficulty, from 0, easy. Old scores without one come from games without computer ships, and those count as easy. */
export function scoresOn(level: number, scores: HighScore[]): HighScore[] {
  return scores.filter((s) => (s.difficulty ?? 0) === level);
}

/** The list to open: the wanted one, unless it is empty and another isn't. */
export function firstLevel(wanted: number, scores: HighScore[]): number {
  if (scoresOn(wanted, scores).length > 0) return wanted;
  const filled = DIFFICULTIES.findIndex((_, level) => scoresOn(level, scores).length > 0);
  return filled < 0 ? wanted : filled;
}

/** The place that a run got in its list, from 1, or null when it isn't among the best. */
export function placeOf(run: Run, scores: HighScore[]): number | null {
  const at = scores.findIndex((s) => s.game === run.game && s.match === run.match && s.ship === run.ship);
  return at < 0 ? null : at + 1;
}

/** Fills the box below the results with the list that the match counts for. The run that just ended is marked. An empty list shows nothing.
 * @param level The difficulty of the computer ships now. The run can be in an easier list, if it was changed during the match. */
export function showResultScores(all: HighScore[], run: Run, level: number): void {
  const root = document.querySelector<HTMLElement>('#results-scores')!;
  const own = all.find((s) => placeOf(run, [s]));
  const shown = own ? own.difficulty ?? 0 : level;
  const scores = scoresOn(shown, all);
  root.hidden = scores.length === 0;
  const place = placeOf(run, scores);
  const title = document.createElement('h2');
  const list = `High scores on ${DIFFICULTIES[shown]!.toLowerCase()}`;
  title.textContent = place === 1 ? `${list}: you have the new record!` : place ? `${list}: you are number ${place}!` : list;
  root.replaceChildren(title, tableOf(scores, place));
}

/** Fills the box on the start screen with one list and buttons for the others. It is hidden while there are no scores at all.
 * @param pick Gets the difficulty of the list to show instead.
 * @param remove When given, each score has a button for it. */
export function showScoreLists(all: HighScore[], level: number, pick: (level: number) => void, remove: ((score: HighScore) => void) | null = null): void {
  const root = document.querySelector<HTMLElement>('#start-scores')!;
  root.hidden = all.length === 0;
  const title = document.createElement('h2');
  title.textContent = 'High scores';
  const levels = document.createElement('div');
  levels.className = 'levels';
  levels.setAttribute('role', 'group');
  levels.setAttribute('aria-label', 'Difficulty');
  levels.append(...DIFFICULTIES.map((name, i) => {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = name;
    button.setAttribute('aria-pressed', String(i === level));
    button.onclick = () => pick(i);
    return button;
  }));
  const scores = scoresOn(level, all);
  const empty = document.createElement('small');
  empty.textContent = `No scores on ${DIFFICULTIES[level]!.toLowerCase()} yet.`;
  const more = document.createElement('a');
  more.href = '/statistics.html';
  more.target = '_blank';
  more.textContent = 'Compare the heroes';
  root.replaceChildren(title, levels, scores.length > 0 ? tableOf(scores, null, remove) : empty, more);
}

/** The logo beside the name of somebody who had logged in. It is the one on the button for logging in. */
function loginMark(provider: string): SVGElement | null {
  const logo = PROVIDERS[provider] && document.querySelector<SVGElement>(`#login-${provider} svg`);
  if (!logo) return null;
  const mark = logo.cloneNode(true) as SVGElement;
  const text = `Logged in with ${PROVIDERS[provider]}`;
  mark.setAttribute('class', `login-mark ${provider}`);
  mark.setAttribute('role', 'img');
  mark.removeAttribute('aria-hidden');
  mark.setAttribute('aria-label', text);
  const title = document.createElementNS('http://www.w3.org/2000/svg', 'title');
  title.textContent = text;
  mark.prepend(title);
  return mark;
}

/** The hero of a score. Old scores don't know theirs, and get an empty place, so that the names stay in line. */
function faceOf(score: HighScore): Element {
  if (HEROES[score.hero ?? -1]) return namedPortrait(score.hero!);
  const empty = document.createElement('i');
  empty.className = 'portrait none';
  return empty;
}

function tableOf(scores: HighScore[], place: number | null, remove: ((score: HighScore) => void) | null = null): HTMLTableElement {
  const table = document.createElement('table');
  table.append(...scores.map((score, i) => {
    const row = document.createElement('tr');
    const color = COLORS[score.color % COLORS.length]!;
    const day = new Date(score.when).toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
    const name = score.name || color.name;
    const cells = [`${i + 1}`, name, score.score.toLocaleString(), day];
    row.classList.toggle('own', i + 1 === place);
    row.append(...cells.map((text) => {
      const cell = document.createElement('td');
      cell.textContent = text;
      return cell;
    }));
    row.children[1]!.prepend(faceOf(score));
    const mark = score.provider && loginMark(score.provider);
    if (mark) row.children[1]!.append(mark);
    if (remove) {
      const button = document.createElement('button');
      button.type = 'button';
      button.textContent = '×';
      button.title = `Delete the score of ${name}`;
      button.setAttribute('aria-label', button.title);
      button.onclick = () => remove(score);
      const cell = document.createElement('td');
      cell.append(button);
      row.append(cell);
    }
    return row;
  }));
  return table;
}
