// The JSON messages. server/Messages.cs describes the same ones.

export interface Welcome { type: 'welcome'; id: number; width: number; height: number; tickRate: number; bases: BaseState[]; /** In coins, in the order of ITEMS in shop.ts. */ prices: number[];
  /** Names the game in links. size goes from 0, small, to 2, large. */
  code: string; size: number;
  /** Where others on the same network reach the server, or null when only this computer can. */
  address: string | null;
  /** Names the game in the high scores. */
  scoreId: string;
  /** For whoever made the game, to be the first player again after reloading. */
  hostKey: string | null;
  /** Teaches one new player instead of being an ordinary game. */
  tutorial: boolean }
/** What a new player learns now, as in tutorial.ts, and where the arrow points, if anywhere. */
export interface TutorialState { step: number; x: number | null; y: number | null }
/** A line in the list of games, from /games. host is the nickname of the first player, and can be empty.
 * level goes from 1, easy, to 5, hard, and computers is whether computer ships take the empty places. startsIn is in seconds, or null when it has started. */
export interface GameSummary { code: string; host: string; size: number; level: number; computers: boolean; players: number; maxPlayers: number; startsIn: number | null }
/** A ship of a game that you may join. */
export interface ShipSummary { id: number; name: string; color: number; side: number; hero: number; computer: boolean }
/** A game and who is in it, from /games/ and its code. */
export interface GameDetails { about: GameSummary; ships: ShipSummary[]; /** The most help that the difficulty allows, from 0, none, to 2. */ mostHelp: number }
/** One of the best scores, from /highscores. game, match and ship tell where it was reached. difficulty is a saved number, as levelOf in settings.ts explains, and null in some old scores. */
export interface HighScore { name: string; color: number; score: number; kills: number; size: number; difficulty: number | null; when: string; game: string; match: number; ship: number; /** "google" or "facebook" for a player who had logged in, and null or missing for one who only typed a name. */ provider?: string | null; /** As in HEROES, and null or missing in old scores. */ hero?: number | null }
/** What an account remembers. The parts that nobody has chosen yet are null or missing. */
export interface AccountSettings { name?: string | null; color?: number | null; /** As in Settings. */ help?: number | null; hero?: number | null; newGame?: { size: number; teamSize: number; /** Missing in what was saved before there were five levels. */ level?: number | null; computers: number; listed: number } | null; sound?: { music: number; effects: number; track: number } | null }
/** From /account. logins has "google" and "facebook" when this server offers them, and provider is the one you are logged in with, or null. */
export interface AccountAnswer { logins: string[]; provider: string | null; settings: AccountSettings | null; /** Null when you haven't logged in. */ statistics: Statistics | null }
/** All matches together. Those left before the end are only in matches. best has the best score for each difficulty, by its saved number, and heroes the number of matches with each hero. */
export interface Statistics { matches: number; won: number; lost: number; drawn: number; score: number; kills: number; deaths: number; damage: number; seconds: number; best: number[] | null; heroes: number[] | null;
  /** These two came later, so they can have fewer matches. The latest match is first. */ byHero: HeroTotals[] | null; recent: PlayedMatch[] | null }
/** Everything done with one hero on one difficulty, a saved number, by players or by computer ships. best is the best score, and coins what they were worth. */
export interface HeroTotals { hero: number; difficulty: number; computer: boolean; matches: number; won: number; lost: number; drawn: number; score: number; best: number; kills: number; deaths: number;
  damage: number; baseDamage: number; rocks: number; monsters: number; coins: number; seconds: number }
/** outcome is 0 for won, 1 lost, 2 drawn and 3 left early. */
export interface PlayedMatch { when: string; result: { outcome: number; score: number; kills: number; deaths: number; damage: number; seconds: number; difficulty: number; hero: number; baseDamage: number; rocks: number; monsters: number; coins: number } }
/** The home base of one side. */
export interface BaseState { side: number; x: number; y: number; radius: number }
/** startsIn is how many seconds the waiting room is still open, or null when the game has started, and host the ship of the first player, who can start it, change the level and the computer ships and remove others.
 * level goes from 1, easy, to 5, hard, and computers is whether computer ships take the empty places. */
export interface RoomState { startsIn: number | null; host: number; teamSize: number; level: number; computers: boolean; /** The most help that the difficulty allows, counted as help in ShipState. */ mostHelp: number }
export interface State { type: 'state'; tick: number; wave: number; /** In seconds. */ nextWaveIn: number; match: MatchState; /** The neutral space station, or null when there is none. */ station: StationState | null; /** In the order of teams. */ bases: BaseCondition[]; room: RoomState; ships: ShipState[]; shots: ShotState[]; beams: BeamState[]; rocks: RockState[]; pickups: PickupState[]; /** The last ones, each for a moment. */ crashes: CrashState[]; /** Black holes. */ holes: HoleState[]; monsters: MonsterState[]; /** Null in ordinary games. */ tutorial: TutorialState | null }
/** Body is x and y for each part, with the head first. */
export interface MonsterState { id: number; kind: number; x: number; y: number; angle: number; health: number; maxHealth: number; age: number; body: number[]; /** Seconds, for the Star Kraken and the Gravity Gulper. */ wakesIn: number; /** x, y and age of each burning spot. */ trail: number[]; strikes: { angle: number; length: number; age: number }[]; /** The team that it helps while it is charmed, or null. */ side: number | null; /** In seconds. */ charmedFor: number; frozen: boolean; /** From 1 to 5. */ level: number; /** It was just too strong for a skill. */ resisted: boolean; /** The radius of its head. */ size: number; /** How far away it pulls things in, or 0. */ reach: number }
/** age is in seconds. */
export interface HoleState { x: number; y: number; age: number }
/** Two things that ran into each other. strength goes from 0 to 1, and ships are the ids of those in it. */
export interface CrashState { id: number; x: number; y: number; strength: number; ships: number[] }
/** arrivesIn is in seconds, and guns has where each of them points. */
export interface StationState { x: number; y: number; shield: number; maxShield: number; health: number; maxHealth: number; arrivesIn: number; /** Somebody has just attacked it. */ angry: boolean; guns: number[]; stingers: FighterState[] }
/** A Stinger of the station, or a drone of a base. */
export interface FighterState { id: number; x: number; y: number; angle: number; health: number; maxHealth: number }
export interface MatchState {
  /** Goes up by one with every match. */
  number: number;
  /** 0 is the opening in the base, 1 the match itself and 2 the results. left is how many seconds it has left. */
  phase: number; left: number;
  /** Seconds until bases can be damaged, and whether shield and healing for them can be bought. */
  baseSafeFor: number; baseSales: boolean;
  /** The team that won, or null after a draw and before the end. */
  winner: number | null;
  /** The team that everyone is in, if the other one is empty. Rocks damage its base then. */
  onlySide: number | null;
}
/** healing and shieldComing are paid for but still to come. */
export interface BaseCondition { health: number; maxHealth: number; shield: number; maxShield: number; healing: number; shieldComing: number; /** Whether shots have just hit it, and not only rocks. */ underAttack: boolean; /** Healing and new shield wait while it is attacked. */ workPaused: boolean; gun: GunState; /** Seconds of double damage, after the other team beat the Star Kraken. */ weakFor: number; drones: DronesState }
/** installed tells whether the team has bought the system. waiting is how many are still to be launched, the next one in nextIn seconds. price is for each new drone, once it is installed. */
export interface DronesState { installed: boolean; waiting: number; nextIn: number; most: number; price: number; flying: FighterState[] }
/** level goes from 1, range is from the middle of the base, and nextPrice is null for the best gun. */
export interface GunState { level: number; angle: number; range: number; nextPrice: number | null }
/** vx and vy are units per second, and age is in seconds. */
export interface ShotState { kind: number; color: number; x: number; y: number; vx: number; vy: number; age: number }
/** A laser beam. x and y are where it starts. */
export interface BeamState { color: number; x: number; y: number; angle: number; length: number; age: number }
/** kind counts as PICKUPS in pickups.ts does, and value is what a coin is worth. */
export interface PickupState { id: number; kind: number; value: number; x: number; y: number; vx: number; vy: number; age: number; /** 0 is common, 1 good and 2 rare. */ level: number }
/** size goes from 0, huge, to 3, tiny. */
export interface RockState { id: number; size: number; x: number; y: number; vx: number; vy: number; age: number; health: number; /** By Flint, and dangerous to his opponents. */ thrown: boolean; /** How much light shines out of it, from 0 to 1. There is a monster inside then. */ glow: number; /** The kind of that monster. */ inside: number }
export interface ShipState {
  id: number;
  /** The nickname, which can be empty. */
  name: string;
  color: number; level: number; x: number; y: number; angle: number; thrust: boolean; brake: boolean;
  /** From 0 to maxHealth. A ship with no health left is destroyed until respawnIn, in seconds, has passed. */
  health: number; maxHealth: number; shield: number; respawnIn: number;
  /** Seconds left in which nothing can hit a ship that just came back. */
  protectedFor: number;
  score: number; coins: number;
  /** From 0, the basic gun, to 4. ammunition has what is left for each, but the basic gun never runs out. */
  weapon: number; ammunition: number[];
  side: number;
  /** Safe in its own base, and slow enough there to buy things. */
  inBase: boolean; canShop: boolean;
  /** Coins for the next kind of ship, or null when this is the best one. */
  upgradePrice: number | null;
  /** Seconds until the upgrade is done, while it stays in the base. */
  upgrading: number;
  /** Shield that is paid for and still to come, while it stays in the base. */
  shieldComing: number;
  computer: boolean;
  /** To the other team and its base in this match. */
  damage: number; kills: number; deaths: number;
  /** Whether the small starter items are for sale. */
  canBuyStarters: boolean;
  /** Wants to skip the rest of the results. */
  ready: boolean;
  /** Pickups kept for later, by how much they give, from small to large. */
  savedHealth: number[]; savedShield: number[];
  /** Counts as HEROES in heroes.ts does. */
  hero: number;
  /** Seconds until the skill can be used again. */
  skillReadyIn: number;
  dashing: boolean;
  /** Until it leaves the base for the first time. */
  canPickHero: boolean;
  /** Earned in this match. heroLevel goes from 1 to 6. */
  experience: number; heroLevel: number;
  /** Seconds until the big skill can be used again. */
  bigReadyIn: number;
  /** While Vega is on a ghost lap, and while Bulk holds his umbrella. */
  ghost: boolean; umbrella: boolean;
  /** Health that is paid for and still to come, while it stays in the base. */
  repairing: number;
  /** Flies at half speed after a whistle. */
  slow: boolean;
  /** How it moves, in pixels per second, and the most it can right now. dashFor is in seconds. */
  vx: number; vy: number; topSpeed: number; dashFor: number;
  /** How much help the player gets with picking things up, from 0, none, to 2. The difficulty can allow less than the player wants. */
  help: number;
}
/** Answers { type: 'ping', item: id }. */
export interface Pong { type: 'pong'; id: number }
/** Answers { type: 'name' } when the name is rude, and then the old one stays. */
export interface NameRefused { type: 'nameRefused' }
export interface Input { left: boolean; right: boolean; thrust: boolean; brake: boolean; fire: boolean;
  /** Where a joystick points, in radians, and how far out it is while it thrusts, from 0 to 1. Left out for keys. */
  aim?: number | null; push?: number }
/** Sent as { type: 'settings' }. null leaves the choice to the server, which also refuses a color that is taken. help goes from 0, none, to 2, a lot. */
export interface Settings { color: number | null; help: number }
