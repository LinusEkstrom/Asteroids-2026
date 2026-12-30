import type { HighScore } from './protocol.ts';
import { fetchScores, firstLevel, showScoreLists } from './scores.ts';
import { COLORS } from './ships.ts';

/** The owner opens the start screen with ?owner. It only shows the buttons: the server decides who may delete. */
export const isOwnerPage = (search: string): boolean => new URLSearchParams(search).has('owner');

/** What to say when the server didn't delete a score. */
export function problemFor(status: number, triedPassword: boolean): string {
  if (status === 401) return triedPassword ? 'That password is wrong.' : 'Type the owner password.';
  if (status === 403) return 'This server has no owner password yet. The README says how to choose one.';
  if (status === 429) return 'Too many wrong passwords. Wait a minute.';
  return 'It didn’t work. Try again.';
}

/** Kept until the page closes, so that deleting several scores asks once. */
let password = '';

/** Fills the lists on the start screen, and opens the one for this difficulty, from 0, easy. */
export async function showStartScores(wanted: number): Promise<void> {
  const scores = await fetchScores();
  showLevel(firstLevel(wanted, scores), scores);
}

/** Kept, so that deleting a score doesn't open another list. */
let shownLevel = 0;

function showLevel(level: number, scores: HighScore[]): void {
  shownLevel = level;
  showScoreLists(scores, level, (other) => {
    showLevel(other, scores);
    document.querySelector<HTMLElement>('#start-scores [aria-pressed="true"]')!.focus(); // The buttons are new.
  }, isOwnerPage(location.search) ? askToDelete : null);
}

function askToDelete(score: HighScore): void {
  const dialog = document.querySelector<HTMLDialogElement>('#delete-score')!;
  const box = document.querySelector<HTMLElement>('#delete-password')!;
  const input = document.querySelector<HTMLInputElement>('#owner-password')!;
  const problem = document.querySelector<HTMLElement>('#delete-problem')!;
  const yes = document.querySelector<HTMLButtonElement>('#delete-yes')!;
  const name = score.name || COLORS[score.color % COLORS.length]!.name;
  document.querySelector('#delete-question')!.textContent = `Delete ${name}, ${score.score.toLocaleString()} points?`;
  problem.textContent = '';
  input.value = password;
  yes.disabled = false;
  document.querySelector<HTMLButtonElement>('#delete-no')!.onclick = () => dialog.close();
  dialog.querySelector('form')!.onsubmit = async (e) => {
    e.preventDefault();
    yes.disabled = true;
    const status = await requestDelete(score, input.value);
    yes.disabled = false;
    // 404: it was already gone, for example because it was deleted in another window.
    if (status === 204 || status === 404) {
      password = input.value;
      dialog.close();
      showLevel(shownLevel, await fetchScores());
      return;
    }
    problem.textContent = problemFor(status, input.value !== '');
    if (status === 401) {
      box.hidden = false;
      input.focus();
      input.select();
    }
  };
  dialog.showModal();
}

/** The status code of the answer, or 0 without one. */
async function requestDelete(score: HighScore, password: string): Promise<number> {
  try {
    const response = await fetch('/highscores/delete', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ score, password }),
    });
    return response.status;
  } catch {
    return 0;
  }
}
