import { StateBuffer } from './interpolation.ts';
import { listenToKeyboard } from './keyboard.ts';
import { Panel, SAVED_KINDS, type SavedKind, whyNot } from './panel.ts';
import type { Input, MatchState, Settings, ShipState, State, Welcome } from './protocol.ts';
import { clock, Renderer } from './render.ts';
import { Results } from './results.ts';
import { Shop } from './shop.ts';
import { Sound } from './sound.ts';
import { savedSettings, savedTeam, SettingsPanel } from './settings.ts';

const canvas = document.querySelector<HTMLCanvasElement>('#game')!;
const status = document.querySelector<HTMLElement>('#status')!;
const notice = document.querySelector<HTMLElement>('#notice')!;

let socket: WebSocket | null = null;
let wasPlaying = false;
let input: Input = { left: false, right: false, thrust: false, brake: false, fire: false };
let game: { id: number; world: Welcome; buffer: StateBuffer; renderer: Renderer; state: State | null } | null = null;

function connect(): void {
  const team = savedTeam();
  const ws = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws${team === null ? '' : `?team=${team}`}`);
  socket = ws;

  // The server was probably restarted, perhaps with new code, so fetch the page again.
  ws.onopen = () => { if (wasPlaying) location.reload(); };

  ws.onmessage = (event) => {
    const message = JSON.parse(event.data) as Welcome | State;
    if (message.type === 'welcome') {
      game = { id: message.id, world: message, buffer: new StateBuffer(message), renderer: new Renderer(canvas, message), state: null };
      shop.setPrices(message.prices);
      sendSettings(savedSettings());
      sendInput();
    } else {
      if (!game) return;
      const before = game.state;
      const isNewMatch = before?.match.number !== message.match.number;
      // Nothing should glide or explode on the way from one match to the next.
      if (before && isNewMatch) Object.assign(game, { buffer: new StateBuffer(game.world), renderer: new Renderer(canvas, game.world) });
      game.state = message;
      game.buffer.add(message, performance.now());
      sound.hear(message, game.id, game.world);
      status.textContent = statusFor(message);
      const own = message.ships.find((s) => s.id === game?.id);
      if (own) {
        const home = message.bases[own.side]!;
        showNotice(own, message.match);
        panel.update(message.ships, own, message.wave, home);
        settingsPanel.update(message, own);
        shop.update(own, message.match.baseSales ? home : null);
        results.update(message.match, message.ships, own, message.wave);
        if (message.match.phase === 0 && isNewMatch && document.querySelector<HTMLElement>('#settings')!.hidden) shop.open();
        else if (message.match.phase === 2) shop.close();
        if (before && !isNewMatch) tellAbout(before.match, message.match);
      }
    }
  };

  ws.onclose = (event) => {
    if (game) wasPlaying = true;
    game = null;
    panel.hide();
    shop.close();
    results.hide();
    sound.stop();
    notice.textContent = '';
    status.textContent = event.reason === 'full' ? 'The game is full. Trying again…' : 'Lost the server. Trying again…';
    setTimeout(connect, 1500);
  };
}

function statusFor({ match, wave, nextWaveIn }: State): string {
  if (match.phase === 0) return `The match starts in ${Math.ceil(match.left)}`;
  if (match.phase === 2) return '';
  return `${wave === 0 ? 'Rocks are coming' : `Wave ${wave}`} · next wave in ${clock(nextWaveIn)} · match ends in ${clock(match.left)}`;
}

/** Says when the rules for bases change. */
function tellAbout(before: MatchState, now: MatchState): void {
  if (now.phase !== 1) return;
  if (before.phase === 0) panel.say(now.onlySide === null ? 'Go! Destroy the other base to win' : 'Go! Protect your base from the rocks');
  else if (before.baseSafeFor > 0 && now.baseSafeFor <= 0) panel.say(now.onlySide === null ? 'Bases can be attacked now' : 'Rocks can damage your base now');
  else if (before.baseSales && !now.baseSales) panel.say('No more shield or healing for bases');
}

function showNotice(own: ShipState, match: MatchState): void {
  if (match.phase === 2) notice.textContent = '';
  else if (match.phase === 0) notice.textContent = shop.isOpen ? '' : 'Press B to buy something before the match starts';
  else if (own.health <= 0) notice.textContent = `Your ship was destroyed. Back in your base in ${Math.max(1, Math.ceil(own.respawnIn))}…`;
  else if (own.canShop) notice.textContent = shop.isOpen ? '' : 'Safe in your base. Press B or click it to shop';
  else if (own.inBase) notice.textContent = 'Slow down to shop';
  else if (own.protectedFor > 0) notice.textContent = `Nothing can hit you for ${Math.ceil(own.protectedFor)}…`;
  else notice.textContent = '';
}

function sendInput(): void {
  send({ type: 'input', ...input });
}

function send(message: object): void {
  if (socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
}

function selectWeapon(weapon: number): void {
  send({ type: 'weapon', weapon });
}

/** Uses a saved pickup, or says why not. */
function useSaved(kind: SavedKind): void {
  const own = game?.state?.ships.find((s) => s.id === game?.id);
  if (!own) return;
  const no = whyNot(kind, own);
  if (no) {
    panel.say(no);
    sound.play('refused');
  } else send({ type: 'use', item: SAVED_KINDS[kind].item });
}

function sendSettings(settings: Settings): void {
  send({ type: 'settings', ...settings });
}

const sound = new Sound();
const settingsPanel = new SettingsPanel({
  change: sendSettings,
  team: (team) => send({ type: 'team', team }),
  computers: (wanted) => send({ type: 'computers', ...wanted }),
}, sound);
const panel = new Panel(selectWeapon, useSaved);
const results = new Results(() => send({ type: 'ready' }));
const shop = new Shop({
  buy: (item) => send({ type: 'buy', item }),
  change: (level) => send({ type: 'ship', level }),
  refuse: () => sound.play('refused'),
});

listenToKeyboard((changed) => {
  input = changed;
  sendInput();
}, (number) => {
  // In the shop the number keys buy, and outside it they choose a weapon.
  if (shop.isOpen) shop.press(number);
  else if (number <= 5) selectWeapon(number - 1);
}, (letter) => {
  if (letter === 'P') panel.toggle();
  else if (letter === 'Q') useSaved('health');
  else if (letter === 'E') useSaved('shield');
  else if (letter === 'M') {
    sound.change({ muted: !sound.settings.muted });
    settingsPanel.showSound();
    panel.say(sound.settings.muted ? 'Sound off' : 'Sound on');
  }
  else openShop();
});

function openShop(): void {
  if (!shop.toggle()) panel.say('Fly to your base and stop inside it to shop');
  // They share a corner of the screen.
  if (shop.isOpen) settingsPanel.show(false);
}

document.addEventListener('click', (e) => {
  if (!(e.target instanceof Element) || !e.target.closest('button')) return;
  sound.play('click');
  // The shop would cover the panel that opens.
  if (e.target.closest('#settings-button')) shop.close();
});
canvas.onclick = (e) => { if (game?.renderer.isHome(e.clientX, e.clientY)) openShop(); };
canvas.onmousemove = (e) => { canvas.style.cursor = game?.renderer.isHome(e.clientX, e.clientY) ? 'pointer' : ''; };

function frame(now: number): void {
  if (game?.state) game.renderer.draw(game.buffer.at(now), game.id, now, game.state);
  requestAnimationFrame(frame);
}

connect();
requestAnimationFrame(frame);
