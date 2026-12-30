import { HelpPicker } from './help.ts';
import { portrait } from './heroes.ts';
import { markIcon } from './marks.ts';
import type { ShipState, ShipSummary, State, Welcome } from './protocol.ts';
import { copyFrom, DIFFICULTIES, linkTo, saveTeam } from './settings.ts';
import { COLORS, nameOf } from './ships.ts';
import { TEAMS } from './teams.ts';
import { usesTouch } from './touch-mode.ts';

/** What stands in each place of a team: players first, then computer ships, and null for free places. */
export function placesOf<T extends Pick<ShipSummary, 'id' | 'side' | 'computer'>>(side: number, ships: T[], size: number): (T | null)[] {
  const team = ships.filter((s) => s.side === side).sort((a, b) => Number(a.computer) - Number(b.computer) || a.id - b.id);
  return [...team, ...Array<null>(Math.max(0, size - team.length)).fill(null)];
}

/** The name of a team over its places. ownId is null for someone who isn't in the game. */
export function teamBox(side: number, places: (ShipSummary | null)[], ownId: number | null, mark?: 'teammate' | 'opponent'): HTMLElement {
  const box = document.createElement('div');
  const title = document.createElement('h3');
  title.style.color = TEAMS[side]!.color;
  title.append(...(mark ? [markIcon(mark)] : []), TEAMS[side]!.name);
  const list = document.createElement('ul');
  list.append(...places.map((ship) => {
    const item = document.createElement('li');
    const dot = document.createElement('i');
    if (ship) dot.style.background = COLORS[ship.color % COLORS.length]!.value;
    item.classList.toggle('own', ship !== null && ship.id === ownId);
    item.classList.toggle('open', !ship || ship.computer);
    item.append(dot, ...(ship ? [portrait(ship.hero)] : []), !ship ? 'Free place' : ship.computer ? 'Computer ship' : nameOf(ship, ownId ?? -1));
    return item;
  }));
  box.append(title, list);
  return box;
}

/** Where players gather before the first match. */
export class WaitingRoom {
  private readonly root = document.querySelector<HTMLElement>('#room')!;
  private readonly start = document.querySelector<HTMLButtonElement>('#room-start')!;
  private readonly link = document.querySelector<HTMLInputElement>('#room-link')!;
  private readonly join: (team: number) => void;
  private readonly help: HelpPicker;
  private shown = '';

  constructor(actions: { start: () => void; team: (team: number) => void; help: (help: number) => void }) {
    this.start.onclick = () => { this.start.blur(); actions.start(); };
    this.join = actions.team;
    this.help = new HelpPicker('#room-help', actions.help);
    copyFrom(this.link, document.querySelector<HTMLButtonElement>('#room-copy')!);
    document.querySelector<HTMLButtonElement>('#room-leave')!.onclick = () => { location.href = location.pathname; };
  }

  get isOpen(): boolean {
    return !this.root.hidden;
  }

  update({ room, ships }: State, own: ShipState, { code, address }: Welcome): void {
    if (room.startsIn === null) {
      this.hide();
      return;
    }
    const opens = this.root.hidden;
    this.root.hidden = false;
    document.body.classList.add('waiting');
    document.querySelector('#room-time')!.textContent = String(Math.ceil(room.startsIn));

    const isHost = room.host === own.id;
    const content = JSON.stringify([room.host, room.computers, room.mostHelp, own.help, own.side, ships.map((s) => [s.id, s.name, s.color, s.side, s.computer, s.hero])]);
    if (content !== this.shown) {
      this.shown = content;
      this.link.value = linkTo(code, address);
      this.start.hidden = !isHost;
      this.help.show(own.help, room.mostHelp);
      const host = ships.find((s) => s.id === room.host);
      document.querySelector('#room-note')!.textContent = (room.computers === null ? 'Free places stay empty.' : `Computer ships (${DIFFICULTIES[room.computers]!.toLowerCase()}) play until someone takes their place.`)
        + (isHost || !host ? '' : ` ${nameOf(host, own.id)} can start right away.`);
      document.querySelector('#room-teams')!.replaceChildren(...TEAMS.map((_, side) => this.team(side, ships, own, room.teamSize)));
    }
    if (opens && isHost && !usesTouch()) this.start.focus();
  }

  hide(): void {
    this.root.hidden = true;
    this.shown = '';
    document.body.classList.remove('waiting');
  }

  private team(side: number, ships: ShipState[], own: ShipState, size: number): HTMLElement {
    const places = placesOf(side, ships, size);
    const box = teamBox(side, places, own.id, side === own.side ? 'teammate' : 'opponent');
    if (side !== own.side) {
      const change = document.createElement('button');
      change.type = 'button';
      change.textContent = 'Change to this team';
      change.disabled = !places.some((ship) => !ship || ship.computer);
      change.onclick = () => { saveTeam(side); this.join(side); };
      box.append(change);
    }
    return box;
  }
}
