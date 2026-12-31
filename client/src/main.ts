import { addAccount, loadAccount } from './account.ts';
import { gulperNews, GULPER, isPulled, krakenNews } from './monsters.ts';
import { HeroPicker, savedHero, saveHero, whyNoSkill } from './heroes.ts';
import { StateBuffer } from './interpolation.ts';
import { JoinScreen } from './join.ts';
import { listenToKeyboard, usesLetters } from './keyboard.ts';
import { Panel, SAVED_KINDS, type SavedKind, whyNot, workNotice } from './panel.ts';
import { OwnShip } from './own-ship.ts';
import type { Input, MatchState, NameRefused, Pong, Settings, ShipState, State, Welcome } from './protocol.ts';
import { clock, Renderer } from './render.ts';
import { showStatistics } from './statistics.ts';
import { Results } from './results.ts';
import { WaitingRoom } from './room.ts';
import { droneNews } from './drones.ts';
import { stationNews, STATION_NAME } from './station.ts';
import { Shop } from './shop.ts';
import { Sound } from './sound.ts';
import { addFullScreenButton } from './full-screen.ts';
import { fitScreen } from './screen.ts';
import { changeSettings, forgetTeam, hasJoined, savedName, savedSettings, savedTeam, saveJoined, saveName, saveTeam, SettingsPanel, tabKey } from './settings.ts';
import { type Choice, StartScreen } from './start.ts';
import { TouchControls } from './touch.ts';
import { isShopping, Tutorial } from './tutorial.ts';
import { noticeTouch, usesTouch } from './touch-mode.ts';

const canvas = document.querySelector<HTMLCanvasElement>('#game')!;
const status = document.querySelector<HTMLElement>('#status')!;
const notice = document.querySelector<HTMLElement>('#notice')!;

let socket: WebSocket | null = null;
let wasPlaying = false;
let ping = { id: 0, at: 0 };
const NO_INPUT: Input = { left: false, right: false, thrust: false, brake: false, fire: false };
let input = NO_INPUT;
let game: { id: number; world: Welcome; ownShip: OwnShip; renderer: Renderer; state: State | null } | null = null;

/** The game in the address of the page, or null for the start screen. */
const codeInAddress = () => new URLSearchParams(location.search).get('game');

/** Remembers in this tab that we made the game. */
const HOST_KEY = 'asteroids.host';

/** Joins the game in the address, makes a new one, or finds one that waits for players.
 * @param chosen Whether the player comes from the start screen, rather than by a link.
 * @param fresh Whether the player has just picked a team, so that no other will do. */
function connect(newGame: Exclude<Choice, string> | null = null, chosen = newGame !== null, fresh = false): void {
  const wanted = new URLSearchParams({ name: savedName(), tab: tabKey() });
  if (fresh) wanted.set('fresh', '1');
  if (newGame) for (const [key, value] of Object.entries(newGame)) wanted.set(key, String(value));
  else {
    wanted.set('game', codeInAddress()!);
    const team = savedTeam();
    if (team !== null) wanted.set('team', team);
    const [code, key] = (sessionStorage.getItem(HOST_KEY) ?? '').split(':');
    if (key && code === codeInAddress()) wanted.set('host', key);
  }
  status.textContent = 'Connecting…';
  const ws = new WebSocket(`${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/ws?${wanted}`);
  socket = ws;

  // The server was probably restarted, perhaps with new code, so fetch the page again.
  ws.onopen = () => { if (wasPlaying) location.reload(); };

  ws.onmessage = (event) => {
    const message = JSON.parse(event.data) as Welcome | State | Pong | NameRefused;
    if (message.type === 'welcome') {
      game = { id: message.id, world: message, ownShip: new OwnShip(message.id, message, new StateBuffer(message)), renderer: new Renderer(canvas, message), state: null };
      // From now on the address is the link to this game, so reloading the page comes back to it.
      if (codeInAddress() !== message.code) history.pushState(null, '', `?game=${message.code}`);
      if (message.hostKey) sessionStorage.setItem(HOST_KEY, `${message.code}:${message.hostKey}`);
      saveJoined(message.code);
      document.body.classList.add('playing');
      settingsPanel.showGame(message);
      shop.setPrices(message.prices);
      document.body.classList.toggle('learning', message.tutorial);
      sendSettings(savedSettings());
      if (savedHero() !== null && !message.tutorial) sendHero(savedHero()!);
      sendInput();
      measureDistance();
    } else if (message.type === 'pong') {
      if (message.id === ping.id) game?.ownShip.measured(performance.now() - ping.at, performance.now());
    } else if (message.type === 'nameRefused') {
      settingsPanel.refuseName(game?.state?.ships.find((s) => s.id === game?.id)?.name ?? '');
      sound.play('refused');
    } else {
      if (!game) return;
      const before = game.state;
      const isNewMatch = before?.match.number !== message.match.number;
      // Nothing should glide or explode on the way from one match to the next.
      if (before && isNewMatch) {
        game.ownShip.restart(new StateBuffer(game.world));
        game.renderer = new Renderer(canvas, game.world);
      }
      game.state = message;
      game.ownShip.add(message, performance.now());
      sound.hear(message, game.id, game.world);
      status.textContent = statusFor(message);
      const own = message.ships.find((s) => s.id === game?.id);
      if (own) {
        const home = message.bases[own.side]!;
        showNotice(own, message);
        panel.update(message.ships, own, message.wave, home);
        settingsPanel.update(message, own);
        const settingsAreOpen = !document.querySelector<HTMLElement>('#settings')!.hidden;
        // Not on a phone, where the shop covers most of the game and takes the place of the joystick.
        shop.update(own, message.match.baseSales ? home : null, message.match.phase === 1 && message.room.startsIn === null && !usesTouch() && !settingsAreOpen && (!message.tutorial || isShopping(message.tutorial.step)));
        if (tutorial.update(message.tutorial, own, shop.isOpen, message.tutorial !== null && whyNoSkill(own, message, game.world) === null)) {
          shop.close();
          sound.play('chime');
        }
        touch.update(own, home, shop.isOpen);
        document.body.classList.toggle('results', message.match.phase === 2);
        room.update(message, own, game.world);
        results.update(message.match, message.ships, own, message.wave, game.world.scoreId, message.room.computers ? message.room.level : 1);
        heroes.forEach((picker) => picker.show(own.hero));
        // Also for those who join later, so that they can choose a hero too.
        if (message.tutorial) { /* It says itself when to shop. */ }
        else if ((message.match.phase === 0 || message.match.phase === 1 && !before && own.canPickHero) && message.room.startsIn === null && (isNewMatch || before!.room.startsIn !== null) && !settingsAreOpen) shop.open();
        else if (message.match.phase === 2) shop.close();
        if (before && !isNewMatch) {
          tellAbout(before.match, message.match);
          tellAboutStation(before, message);
          tellAboutDrones(before, message);
          tellAboutMonsters(before, message);
        }
      }
    }
  };

  ws.onclose = (event) => {
    if (game) wasPlaying = true;
    leaveGame();
    if (event.reason === 'name' && !chosen) {
      // The start screen doesn't show games that need a link, so join without the old name instead of losing the link.
      saveName('');
      connect(null, false, fresh);
      return;
    }
    if (event.reason === 'team') {
      status.textContent = '';
      join.open(codeInAddress()!, 'That team is full now. Pick the other one, or wait for a place.');
      return;
    }
    const refusal = REFUSALS[event.reason];
    if (refusal || newGame && !wasPlaying) {
      // After a break, reloading the page brings you back.
      if (event.reason !== 'idle') history.replaceState(null, '', location.pathname);
      showStart(refusal ?? "Can't reach the server. Is it running?");
      return;
    }
    status.textContent = 'Lost the server. Trying again…';
    setTimeout(() => connect(null, false, fresh && !wasPlaying), 1500);
  };
}

/** Puts away everything that belongs to a game. */
function leaveGame(): void {
  document.body.classList.remove('playing', 'learning');
  touch.letGo();
  game = null;
  panel.hide();
  shop.close();
  results.hide();
  room.hide();
  tutorial.hide();
  sound.stop();
  notice.textContent = '';
}

/** Leaves this game for another one, without loading the page again, because that would end full screen on a phone. */
function goOn(choice: Exclude<Choice, string>): void {
  if (socket) {
    socket.onopen = socket.onmessage = socket.onclose = null;
    socket.close();
  }
  leaveGame();
  history.replaceState(null, '', location.pathname);
  connect(choice);
}

const REFUSALS: Record<string, string> = {
  gone: 'That game is over. Start a new one, or join another.',
  full: 'That game is full. Join another, or start a new one.',
  name: "That name can't be used here. Choose another one.",
  busy: 'No more games can be made right now. Wait a minute, or join one instead.',
  guessing: 'Too many links that lead nowhere. Wait a minute and try again.',
  idle: 'You did nothing for 5 minutes, so you left the game. Reload the page to go back.',
  removed: 'The first player has removed you from that game.',
  moved: 'You opened this game in another window, and play there now.',
  fast: 'You were disconnected because your browser sent too much.',
  nonsense: 'You were disconnected because your browser sent something strange.',
};

function showStart(message = ''): void {
  status.textContent = '';
  saveJoined(null);
  start.show(message);
}

function statusFor({ match, wave, nextWaveIn, room, monsters, bases, ships, station }: State): string {
  if (room.startsIn !== null) return '';
  if (match.phase === 0) return `The match starts in ${Math.ceil(match.left)}`;
  if (match.phase === 2) return '';
  const boss = monsters.find((m) => m.wakesIn > 0);
  if (boss) return `The ${boss.kind === GULPER ? 'Gravity Gulper' : 'Star Kraken'} wakes in ${clock(boss.wakesIn)} · match ends in ${clock(match.left)}`;
  const own = ships.find((s) => s.id === game?.id);
  if (station && station.arrivesIn > 0) return `The ${STATION_NAME} arrives in ${clock(station.arrivesIn)} · match ends in ${clock(match.left)}`;
  const power = own ? bases[1 - own.side]!.weakFor : 0;
  if (power > 0 && match.onlySide === null) return `Double damage to the other base for ${clock(power)} · match ends in ${clock(match.left)}`;
  return `${wave === 0 ? 'Rocks are coming' : `Wave ${wave}`} · next wave in ${clock(nextWaveIn)} · match ends in ${clock(match.left)}`;
}

/** Says when the rules for bases change. */
function tellAbout(before: MatchState, now: MatchState): void {
  if (now.phase !== 1) return;
  if (before.phase === 0) panel.say(now.onlySide === null ? 'Go! Destroy the other base to win' : 'Go! Protect your base from the rocks');
  else if (before.baseSafeFor > 0 && now.baseSafeFor <= 0) panel.say(now.onlySide === null ? 'Bases can be damaged now' : 'Rocks can damage your base now');
  else if (before.baseSales && !now.baseSales) panel.say('The shop has nothing more for bases now');
}

/** Says what happens with the neutral station. */
function tellAboutStation(before: State, now: State): void {
  const news = stationNews(before, now);
  if (news) panel.say(news);
}

function tellAboutDrones(before: State, now: State): void {
  const own = now.ships.find((s) => s.id === game?.id);
  const news = own && droneNews(before, now, own.side);
  if (news) panel.say(news);
}

/** A word of warning when a rock with something inside turns up. */
function tellAboutMonsters(before: State, now: State): void {
  if (now.match.phase === 1 && !before.rocks.some((r) => r.glow > 0) && before.monsters.length === 0 && now.rocks.some((r) => r.glow > 0)) panel.say('Something is glowing inside a rock…');
  const own = now.ships.find((s) => s.id === game?.id);
  const news = own && krakenNews(before, now, own.side);
  if (news) panel.say(news);
  const more = gulperNews(before, now);
  if (more) panel.say(more);
}

function showNotice(own: ShipState, { match, room, monsters }: State): void {
  if (match.phase === 2 || room.startsIn !== null) notice.textContent = '';
  else if (own.inBase && workNotice(own)) notice.textContent = workNotice(own);
  else if (match.phase === 0) notice.textContent = shop.isOpen ? '' : `${usesTouch() ? 'Tap Shop' : 'Press B'} to buy something before the match starts`;
  else if (own.health <= 0) notice.textContent = `Your ship was destroyed. Back in your base in ${Math.max(1, Math.ceil(own.respawnIn))}…`;
  else if (own.canShop) notice.textContent = shop.isOpen ? '' : `Safe in your base. ${usesTouch() ? 'Tap Shop to buy' : 'Press B or click it to shop'}`;
  else if (own.inBase) notice.textContent = 'Slow down to shop';
  else if (game && isPulled(own, monsters, game.world)) notice.textContent = 'The Gravity Gulper is pulling you in. Fly away from it!';
  else if (own.protectedFor > 0) notice.textContent = `Nothing can hit you for ${Math.ceil(own.protectedFor)}…`;
  else notice.textContent = '';
}

function sendInput(): void {
  // Nobody can steer while the heroes to choose from cover the game. The ship slows down.
  const now = tutorial.isOpen ? { ...NO_INPUT, brake: true } : input;
  game?.ownShip.press(now, performance.now());
  send({ type: 'input', ...now });
}

/** Asks the server for an answer, to see how long that takes. */
function measureDistance(): void {
  if (!game) return;
  ping = { id: ping.id + 1, at: performance.now() };
  send({ type: 'ping', item: ping.id });
}
setInterval(measureDistance, 1000);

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

/** Uses the hero's skill, or the big one, or says why not. */
function useSkill(big: boolean): void {
  const state = game?.state;
  const own = state?.ships.find((s) => s.id === game?.id);
  if (!own || state!.match.phase === 2 || room.isOpen) return;
  const no = whyNoSkill(own, state!, game!.world, big);
  if (no) {
    panel.say(no);
    sound.play('refused');
  } else send({ type: 'skill', item: big ? 1 : 0 });
}

function sendHero(hero: number): void {
  send({ type: 'hero', hero });
}

function sendSettings(settings: Settings): void {
  send({ type: 'settings', ...settings });
}

noticeTouch();
// The settings of an account have to be there before the rest of the page reads them.
const aboutLogin = await loadAccount();
const sound = new Sound();
const start = new StartScreen((choice) => {
  forgetTeam();
  if (typeof choice !== 'string') return connect(choice);
  history.pushState(null, '', `?game=${choice}`);
  look(true);
});

/** Shows who is in the game in the address before joining it, unless it still waits for players. */
function look(chosen: boolean): void {
  cameByLink = !chosen;
  status.textContent = '';
  join.open(codeInAddress()!);
}
let cameByLink = false;
const join = new JoinScreen({
  wait: () => connect(null, !cameByLink),
  join: (team) => {
    saveTeam(team);
    connect(null, !cameByLink, true);
  },
  leave: (refusal) => {
    history.replaceState(null, '', location.pathname);
    showStart(refusal === null ? '' : REFUSALS[refusal]);
  },
});
const settingsPanel = new SettingsPanel({
  change: sendSettings,
  name: (name) => send({ type: 'name', name }),
  team: (team) => send({ type: 'team', team }),
  computers: (wanted) => send({ type: 'computers', item: wanted ? 1 : 0 }),
  level: (level) => send({ type: 'level', level }),
  remove: (ship) => send({ type: 'remove', ship }),
}, sound);
const panel = new Panel(selectWeapon, useSaved, useSkill);
const room = new WaitingRoom({ start: () => send({ type: 'start' }), team: (team) => send({ type: 'team', team }), help: (help) => sendSettings(changeSettings({ help })) });
const heroes = ['#room-heroes', '#shop-heroes'].map((id) => new HeroPicker(document.querySelector<HTMLElement>(id)!, sendHero));
const results = new Results(() => send({ type: 'ready' }));
const shop = new Shop({
  buy: (item) => send({ type: 'buy', item }),
  refuse: () => sound.play('refused'),
});

// After the shop, whose tiles it points at.
const tutorial = new Tutorial({
  hero: (hero) => {
    saveHero(hero);
    sendHero(hero);
  },
  opened: (isOpen) => {
    if (isOpen) touch.letGo();
    sendInput();
  },
  skip: (step) => send({ type: 'skip', item: step }),
  goOn,
  leave: () => { location.href = location.pathname; },
  hurt: () => sound.play('hit', 0.7),
  hasSound: () => !sound.settings.muted,
});

const touch = new TouchControls({
  steer: (thumbs) => {
    input = { left: false, right: false, brake: false, ...thumbs };
    sendInput();
  },
  weapon: selectWeapon,
  use: useSaved,
  skill: useSkill,
  shop: openShop,
  stats: () => { if (!tutorial.chooseHero()) panel.toggle(); },
});
document.querySelector('#panel-hero')!.addEventListener('click', (e) => { if (!(e.target as Element).closest('button')) tutorial.chooseHero(); });

listenToKeyboard((changed) => {
  input = changed;
  sendInput();
}, (number) => {
  if (!game) return;
  // In the shop the number keys buy, and outside it they choose a weapon.
  if (shop.takesKeys) shop.press(String(number));
  else if (number <= 5) selectWeapon(number - 1);
}, (letter) => {
  if (!game && letter !== 'M') return;
  if (letter === 'P') panel.toggle();
  else if (letter === 'Q' || letter === 'E') {
    // In the shop they buy for the base, and just after it has closed they do nothing, so that no saved one is used by mistake.
    if (shop.takesKeys) shop.press(letter);
    else if (!shop.hasJustClosed) useSaved(letter === 'Q' ? 'health' : 'shield');
  }
  else if (letter === 'R' && shop.takesKeys) shop.press(letter);
  else if (letter === 'R' || letter === 'F') useSkill(letter === 'F');
  else if (letter === 'H') tutorial.chooseHero();
  else if (letter === 'M') {
    sound.change({ muted: !sound.settings.muted });
    settingsPanel.showSound();
    panel.say(sound.settings.muted ? 'Sound off' : 'Sound on');
  }
  else openShop();
}, () => {
  if (!shop.takesKeys || usesLetters()) return false;
  shop.press('W');
  return true;
}, (code) => tutorial.press(code));

function openShop(): void {
  // B or a click on the way in is meant to open the shop, not to close it again.
  if (room.isOpen || shop.hasJustOpenedItself) return;
  if (!shop.toggle()) panel.say('Fly to your base and stop inside it to shop');
  // They share a corner of the screen.
  if (shop.isOpen) settingsPanel.show(false);
}

document.addEventListener('click', (e) => {
  if (!(e.target instanceof Element) || !e.target.closest('button') || e.target.closest('#touch')) return;
  sound.play('click');
  // The shop would cover the panel that opens.
  if (e.target.closest('#settings-button')) shop.close();
});
canvas.onclick = (e) => { if (game?.renderer.isHome(e.clientX, e.clientY)) openShop(); };
canvas.onmousemove = (e) => { canvas.style.cursor = game?.renderer.isHome(e.clientX, e.clientY) ? 'pointer' : ''; };

addFullScreenButton();
addAccount(showStatistics, () => { if (game) send({ type: 'logout' }); });

function frame(now: number): void {
  fitScreen();
  if (start.isOpen || join.isOpen) start.draw(canvas, now);
  if (game?.state) {
    const scene = game.ownShip.at(now);
    game.renderer.draw(scene, game.id, now, game.state);
    const [target, own] = [game.state.tutorial, scene.ships.find((s) => s.id === game!.id)];
    const stop = own && target ? tutorial.wayToStop(own.vx, own.vy) : null;
    if (stop) game.renderer.drawWay(stop, now);
    if (own && target && target.x !== null && target.y !== null) game.renderer.drawGuide(own, { x: target.x, y: target.y }, tutorial.isStuck, now);
  }
  requestAnimationFrame(frame);
}

// The back button leaves the game, and forward returns to it.
addEventListener('popstate', () => location.reload());

// A page that closes says goodbye, so that a computer takes over the ship at once.
addEventListener('pagehide', () => socket?.close());

if (codeInAddress() && hasJoined(codeInAddress()!)) connect();
else if (codeInAddress()) look(false);
else if (new URLSearchParams(location.search).get('learn')) connect({ tutorial: 1 });
else showStart(aboutLogin);
requestAnimationFrame(frame);
