import { portrait } from './heroes.ts';
import type { MatchState, ShipState } from './protocol.ts';
import { fetchScores, showResultScores } from './scores.ts';
import { COLORS, nameOf } from './ships.ts';
import { TEAMS } from './teams.ts';

const WAIT_MS = 1800;

/** The heading and the line below it, for the player on this side. */
export function outcome(match: MatchState, side: number, wave: number): { title: string; text: string } {
  if (match.onlySide !== null) {
    return match.winner === side
      ? { title: 'You held out!', text: `Your base survived the rocks for the whole match, up to wave ${wave}.` }
      : { title: 'Your base is destroyed', text: `The rocks won in wave ${wave}.` };
  }
  if (match.winner === null) return { title: 'A draw', text: 'Both bases were in the same shape when the time ran out.' };
  const title = `The ${TEAMS[match.winner]!.name} win!`;
  return { title, text: match.winner === side ? 'Your team won the match.' : 'Your team lost. Get them in the next one.' };
}

/** The table shown between two matches. */
export class Results {
  private readonly root = document.querySelector<HTMLElement>('#results')!;
  private readonly button = document.querySelector<HTMLButtonElement>('#results-ready')!;
  private shown = '';
  private endedAt = 0;
  private scoresFor = '';

  constructor(ready: () => void) {
    this.button.onclick = () => { this.button.blur(); ready(); };
    document.querySelector<HTMLButtonElement>('#results-lobby')!.onclick = () => { location.href = location.pathname; };
  }

  update(match: MatchState, ships: ShipState[], own: ShipState, wave: number, code: string, computers: number | null): void {
    // Wait a little, so that the explosion can be seen.
    if (match.phase !== 2) this.endedAt = 0;
    else this.endedAt ||= performance.now();
    this.root.hidden = match.phase !== 2 || performance.now() - this.endedAt < WAIT_MS;
    if (this.root.hidden) return;

    const run = { game: code, match: match.number };
    if (this.scoresFor !== JSON.stringify(run)) {
      this.scoresFor = JSON.stringify(run);
      void fetchScores().then((scores) => showResultScores(scores, { ...run, ship: own.id }, computers ?? 0));
    }
    const content = JSON.stringify([match.number, Math.ceil(match.left), own.side, ships.map((s) => [s.id, s.name, s.color, s.side, s.ready])]);
    if (content === this.shown) return;
    this.shown = content;

    const { title, text } = outcome(match, own.side, wave);
    const heading = this.root.querySelector('h2')!;
    heading.textContent = title;
    heading.style.color = TEAMS[match.winner ?? own.side]!.color;
    this.root.querySelector('p')!.textContent = text;
    const players = ships.filter((s) => !s.computer);
    this.button.disabled = own.ready;
    this.button.textContent = players.length === 1 ? 'Play again'
      : own.ready ? `Waiting for the others (${players.filter((s) => s.ready).length} of ${players.length} ready)` : 'Ready for the next match';
    document.querySelector('#results-next')!.textContent = `Next match in ${Math.ceil(match.left)}`;

    // The winners first, and the best player first in each team.
    const first = match.winner ?? 0;
    const rows = [...ships].sort((a, b) => Number(b.side === first) - Number(a.side === first) || b.score - a.score || a.id - b.id);
    this.root.querySelector('tbody')!.replaceChildren(...rows.map((ship) => {
      const row = document.createElement('tr');
      const color = COLORS[ship.color % COLORS.length]!;
      const name = document.createElement('th');
      const dot = document.createElement('i');
      dot.style.background = color.value;
      name.append(dot, portrait(ship.hero), nameOf(ship, own.id));
      const team = document.createElement('td');
      team.textContent = TEAMS[ship.side]!.name;
      team.style.color = TEAMS[ship.side]!.color;
      row.classList.toggle('own', ship.id === own.id);
      row.append(name, team, ...[ship.score, ship.damage, ship.kills, ship.deaths].map((value) => {
        const cell = document.createElement('td');
        cell.textContent = String(value);
        return cell;
      }));
      return row;
    }));
  }

  hide(): void {
    this.root.hidden = true;
  }
}
