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

/** The place that a run got, from 1, or null when it isn't among the best. */
export function placeOf(run: Run, scores: HighScore[]): number | null {
  const at = scores.findIndex((s) => s.game === run.game && s.match === run.match && s.ship === run.ship);
  return at < 0 ? null : at + 1;
}

/** Fills a box with the list. The run that just ended is marked. An empty list shows nothing. With remove, each score has a button for it. */
export function showScores(box: string, scores: HighScore[], run: Run | null = null, remove: ((score: HighScore) => void) | null = null): void {
  const root = document.querySelector<HTMLElement>(box)!;
  root.hidden = scores.length === 0;
  const place = run && placeOf(run, scores);
  const title = document.createElement('h2');
  title.textContent = place === 1 ? 'High scores: you have the new record!' : place ? `High scores: you are number ${place}!` : 'High scores';
  const table = document.createElement('table');
  table.append(...scores.map((score, i) => {
    const row = document.createElement('tr');
    const color = COLORS[score.color % COLORS.length]!;
    const day = new Date(score.when).toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
    const name = score.name || color.name;
    const cells = [`${i + 1}`, name, score.score.toLocaleString(), DIFFICULTIES[score.difficulty ?? -1] ?? '', day];
    row.classList.toggle('own', i + 1 === place);
    row.append(...cells.map((text) => {
      const cell = document.createElement('td');
      cell.textContent = text;
      return cell;
    }));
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
  root.replaceChildren(title, table);
}
