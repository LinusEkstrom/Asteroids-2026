# Asteroids-2026

A multiplayer Asteroids game for the browser with a C# server. On the start screen you join a game or make a new one, in a small, medium or large world and with 1 to 4 ships in each team. Each game has up to 8 ships in a wrapping world. Ships that collide bounce off each other and lose health, more the harder they hit. Pick your color under "Game" in the top right corner. There are three ships, and the tougher they are, the bigger and slower. Shots cost 10 health each. Rocks arrive in waves and split into smaller ones when they break. Breaking rocks and destroying ships gives points, and rocks can leave coins and power-ups: fly over them to take them. A destroyed ship loses its extra weapons and half its coins, or 3/8 with some help and a quarter with a lot of help.

"Learn to play" on the start screen is a short tutorial for one player, in English or Swedish: fly, stop, shoot, shop, use missiles, and beat a moth, repair the ship, choose a hero and try the skill, and beat a weak base. A voice reads it out loud, if the phone or computer has one for that language. A destroyed ship starts again in its base. The tutorial gives the most help, so the ship also heals slowly. The address with `/?learn=1` at the end starts it directly.

| Key | Weapon | One power-up holds |
| --- | --- | --- |
| 1 | Basic gun | Never runs out |
| 2 | Heavy shots, three times the damage | 40 shots |
| 3 | Laser, goes through everything in its way | 10 beams |
| 4 | Homing missiles, twice the damage of the basic gun. They turn a little towards the nearest opponent or monster in front of them, or a rock if there is none, but a ship that moves aside in time gets away | 5 missiles, and you can have 10 |
| 5 | Cluster bomb, splits into 5 bomblets and then 20 fragments that keep flying forward, 10 damage each | 3 bombs |

Other power-ups give you 25, 50 or 100 shield or health, up to your ship's maximum. If it doesn't all fit, it is saved, up to three of each. Q uses saved health and E saved shield, and they are lost with the ship. Power-ups come in three levels. Common ones are 25 shield or health, heavy shots and homing missiles. Good ones, with a blue ring, are 50 shield or health and the laser. Rare ones, with golden rays, are 100 shield or health and cluster bombs. The first wave only drops common ones, and later waves drop better ones. Anyone who wants help can choose some or a lot when making a game, in the waiting room, when joining, or later under "Game", and only for their own ship, so that children and beginners can play with others. Level 1 and 2 allow any help, level 3 and 4 only some, and level 5 none. With help you pick things up from farther away and lose fewer coins when destroyed. It also heals your ship slowly wherever you are, 1 health in 5 seconds with some and in 2 seconds with a lot. P or a click makes the stats panel smaller. 

On a phone or tablet you play with your thumbs, with the phone sideways. The left one holds a joystick: the ship turns to where it points, and pushing it further out makes the ship faster. Pull it only a little to turn without thrust, and let go to drift on. The buttons on the right fire, use the hero's skills and saved pickups, and change weapon. Inside your base, the fire button opens the shop. The strip in the top left corner shows your health and coins, and a tap on it shows all the stats. The controls appear when you touch the screen, and go away when you steer with keys.

The button in the top right corner fills the screen with the game, and takes you back. iPhones don't let web pages do that, so there it explains how to put the game on the home screen: open it in Safari, tap Share and Add to Home Screen, and start it from its icon.

There are two teams, the Comets and the Meteors. You start in the one with fewer players, or pick one when the game has already started. You can change in the waiting room, or under "Game" in the top right corner before a match begins and after it ends, as long as the other team has room. During a match you can't, because it would be a way out of a fight. Opponents have a small diamond over them and teammates a small triangle, both in the color of their team. Bars below a ship show its shield and health. Your own always show, and flash red below 25% health. Those of others show when they are damaged or have a shield. A damaged ship leaves smoke below 75% health, and burns below 30%. Teammates can't hurt each other, so put everyone in one team to play together against the rocks.

Each game has a difficulty from level 1, easy, to 5, hard. It sets how good computer ships, monsters, base guns and drones are, and is the same for everyone in the game. Help for a single player is a separate choice. With the checkbox **Computer ships**, they take the places that no player has. Whoever made the game can change both later under "Game". The numbers for each level are in tables like the one in `server/Game/ComputerPilot.cs`. A player who joins takes over one of their ships, and when a player leaves, a computer takes over the ship with everything it has, as long as someone else is still playing. If you reload the page, or come back in the same browser tab within a minute, you get your own ship back and the match goes on. A game that you play alone stands still meanwhile.

A new game waits 30 seconds for others before its first match. It is in the list on the start screen meanwhile, and "Find a game" there joins one that waits. Whoever made the game can start it at once with "Start now". It also starts at once when players have all places. To wait for longer, set for example `"Match": { "Waiting": 60 }` in `server/appsettings.json`.

Joining a game that has started, from the list or by a link, first shows who is in it, and you pick a hero and a team there. If your connection breaks without a goodbye, a computer takes over your ship within about 12 seconds.

You also pick a hero, in the waiting room or in the shop before you leave your base for the first time. Any hero can fly any ship. R uses the hero's skill, and F the big skill that comes at level 3. Neither works inside your base:

| Hero | Role | R | F |
| --- | --- | --- | --- |
| **Vega Vroom** | Dasher: speeds up 15% quicker and flies 10% faster, but has 15% less health | Dash: a burst of speed, every 8 s | Ghost lap: nothing can hit her for 2 s, but she can't fire, every 45 s |
| **Uncle Bulk** | Defender: within reach of the gun of his own base, 50% more damage to rocks and 15% more to opponents, but speeds up 15% slower | 25 shield for himself and teammates nearby, every 20 s | Umbrella: stops the other team's shots, and rocks, around him for 4 s, every 60 s |
| **Magda Magnet** | Collector: coins are worth 20% more, but 10% less damage to opponents and their base | Pulls in coins and pickups from a cone in front of her, 100 degrees wide, every 12 s | Black hole: drags in rocks and opponents for 3 s, every 50 s |
| **Flint Pebble** | Miner: 25% more damage to rocks, but 15% less to opponents and their base | Hurls the nearest rock forward for 60 damage, every 10 s | Rock shower: eight rocks in a fan, 25 damage each, every 50 s |
| **Wilma Whistle** | Hunter: 25% more damage to monsters, but 15% less to opponents and their base | Sharp whistle: monsters nearby freeze, and opponents fly at half speed for 2 s, every 12 s | New best friend: the nearest monster helps her for a while, every 60 s |

The differences in damage count for shots and lasers. Skills do the same for everyone.

A charmed monster has hearts over it, and the triangle or diamond of the team that it helps. That team can't hurt it, and it can't hurt them. Glow moths circle Wilma and bite opponents who come close, a rock worm also eats rocks around her, and a coin ray brings her all coins nearby and burns opponents with its trail. What it destroys counts as hers. If no monster is near, three glow moths come. When the time is up, or Wilma is destroyed, it is wild again, but leaves her alone for 5 seconds.

Monsters have a level from 1 to 5, and Wilma's hero level decides for how long her skills work on them. If one is too strong, it says so, and F takes another monster or the three moths. Seconds that monsters freeze and, after the slash, stay charmed:

| Monster level | Hero level 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- |
| 1: glow moths | 3 | 3.5 | 4 / 30 | 4.5 / 35 | 5 / 40 | 5.5 / 45 |
| 2: coin ray | 2 | 2.5 | 3 / 25 | 3.5 / 30 | 4 / 35 | 4.5 / 40 |
| 3: rock worm | 1 | 1.5 | 2 / 20 | 2.5 / 25 | 3 / 30 | 3.5 / 35 |
| 4: rock worm that has eaten four rocks | 0.3 | 0.5 | 1 / 8 | 1.5 / 12 | 2 / 16 | 2.5 / 20 |
| 5: Star Kraken and Gravity Gulper | no | no | 0.3 / no | 0.5 / no | 1 / no | 1.5 / no |

A new monster only needs a `Level`; the table is `Taming` in `server/Game/Hero.cs`.

Breaking rocks and destroying ships gives experience, and teammates nearby get half as much. There are six levels in each match. Levels 2, 4 and 6 give 5% more health and damage each, level 3 the big skill, and at level 5 both skills are ready 20% sooner. Levels are kept when you are destroyed and start over with the next match.

Each team has a home base in its half of the world. The house at the edge of your screen points to yours. You start there, and come back there when you are destroyed. Nothing can hurt you inside it, but you can't fire from there. Your ship slows down by itself inside it, unless you thrust and it takes a second or two, so brake if you are in a hurry. A repair takes a while, 10 health a second, and so does shield that you buy, 10 a second. You can shop meanwhile. If you leave early, you get coins back for the rest. The shop opens by itself when you have come to your base and slowed down. Close it with B if it is in the way, and it stays closed until your next visit. On a phone you open it with the Shop button instead, because it covers most of the game. Press B, or click the base, to open it again, and buy weapons, repairs, a shield or a ship upgrade with the keys 1 to 7, and repairs, shield and better guns and drones for the base with Q, W, E and R. If you steer with WASD, W still thrusts, so click to buy shield for the base. You start in a Scout and upgrade one step at a time: to a Fighter for 150 coins, and from there to a Cruiser for 250. An upgrade takes 5 seconds, also while the ship is being repaired. It adds health but doesn't repair damage, and if you leave early you get all the coins back. You can't go back to a smaller ship, and you keep yours when you are destroyed.

### Drones

A drone defense system for the base costs 150 coins and comes with five drones. They are launched one every 10 seconds, so it takes a while until all of them fly. They circle the base and fly out at opponents who come nearer than 700, or who shoot at the base or at a drone. If there are none, they go for monsters, and for rocks that are about to hit the base. They have 30 health and do 5 damage a shot on level 5, just like the Stingers of the space station, and less on easier games. A lone small ship has to deal with them first, and a Cruiser gets through.

Lost drones aren't replaced by themselves. New ones cost 15 coins each, and the shop sells as many as are missing, or as many as you can afford. Whoever destroys a drone gets 25 points, 10 experience and a coin worth 5. The system is lost at the next match. Computer ships from level 2 buy drones too. The numbers are in `server/Game/BaseDrones.cs`, and those that drones and Stingers share in `Fighter.cs`.

### Monsters

Monsters belong to no team, and anyone can hunt them. Whoever hits one last gets the points and experience, and what it leaves is for whoever picks it up. Ships in a base are safe, and base guns shoot monsters that come close. Some hide in rocks, and light shines out through the cracks. The harder the game, the fainter the light. On lower levels, monsters are slower, weaker and see less far.

| Monster | Where | What it does | Reward |
| --- | --- | --- | --- |
| **Rock worm** | In huge rocks with an orange glow, from wave 2 | Hunts ships and bites for 20. Eats rocks and grows | 200 points, 100 experience, 50 coins and a good power-up |
| **Glow moths** | Five in a large rock with a green glow, from minute 1 | Chase engine flames and bite for 10. Stop thrusting, and they forget you | 20 points, 10 experience and 5 coins each |
| **Coin ray** | Glides around from minute 4, one at a time | Swallows coins nobody picked up. Flees when it is hit, and leaves a trail that burns | 150 points, 80 experience, a good power-up, 25 coins and all it has swallowed |
| **Star Kraken** | Between the bases at minute 7, and again at minute 12 if it was beaten. A purple star points to it | Strikes for 40 with arms that reach 400, or 660 at a ship that hurts it. A red lane shows where, so move aside. Heals if left alone for 10 s | 500 points, 300 experience, two rare and three good power-ups, 100 coins, 50 more coins for each in the team, and double damage to the other base for 90 s |
| **Gravity Gulper** | In the corner of the world, far from both bases, once at minute 5. A red mouth points to it | Pulls in ships, rocks, pickups and other monsters from 480 away, or up to 620 when it has eaten. Whatever reaches its teeth is gone. Shoot it from outside the dashed circle | 500 points, 300 experience, two rare and three good power-ups, 100 coins, 10 more for each meal, and the coins and power-ups it has swallowed |

![The Gravity Gulper pulls in a ship and three rocks](docs/gravity-gulper.jpg)

The Gravity Gulper gets stronger from everything it eats: a huge rock counts as one meal, smaller ones as less, another monster as one and a ship as two. Each meal gives it 120 more health and a longer and harder pull, up to ten meals. After that, eating only heals it. So break the rocks around it before it gets them. In the outer third of its pull every ship can still get away with full thrust, but close to the mouth none can without a dash. An umbrella doesn't help, but a whistle from a Wilma at level 3 or more stops the pull for a moment.

If everyone is on the same team, the Star Kraken goes for your base. The numbers are in `Monster.cs`, `GlowMoth.cs`, `CoinRay.cs`, `StarKraken.cs` and `GravityGulper.cs` in `server/Game`, and the times in `Match.cs`.

## Play

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). `dotnet --list-sdks` shows what you have.

1. Double-click `start.cmd`, or run `dotnet run --project server`.
2. Open http://localhost:3000 and start a game. To try two players, join it from a second browser window.
3. Fly: on a computer, turn with ← → or A D, thrust with ↑ or W, brake with ↓ or S, fire with space, and choose a weapon with 1 to 5.

The world has no edges: fly far enough in one direction and you come back to where you started. With `start.cmd`, only your own computer can reach the game.

### Play with others at home

1. Double-click `start-wifi.cmd` instead, or run `dotnet run --project server -- --wifi`.
2. If Windows Firewall asks, allow private networks only.
3. The window shows an address such as `http://192.168.1.20:3000`. Others on the same Wi-Fi open it in their browser and pick your game. "Game" in the top right corner also has a link straight into the game that you are in.

Anyone on that network can join, so only use it on a network you trust. If the other computer can't connect, check that both are on the same Wi-Fi (not a guest network), that Windows has your Wi-Fi set to Private network, and that Asteroids.Server is allowed for private networks in Windows Firewall.

### Playing from far away

The server decides everything, 60 times a second, and tells the pages 20 times a second. That is text that hardly changes, so it is compressed on the way to other computers, to about a tenth of its size.

A key press takes time to reach the server and come back. When that is 15 ms or more, the page draws your own ship ahead by that time, following the same rules as the server (`client/src/flight.ts` and `own-ship.ts`), so it turns as fast as at home. Skills, damage and pickups still wait for the server. After changing how ships fly, run `FlightTests` once with `UPDATE_FLIGHTS=1`, and change `flight.ts` until the client tests pass.

### Who can join, and limits

A new game is only for those with the link, unless you choose "Anyone" when you make it. On your own computer and network, every game is listed. The first player can start the match early, change the computer ships and remove other players under "Game". Whoever is removed can't come back from the same address, unless it is also the first player's address. If the first player leaves, the next one takes over.

Rude nicknames in Swedish or English are refused. The list of words is in `server/RudeNames.cs`. It stops the obvious ones, not everything.

Visitors from outside your network also have limits, so that nobody can take all the room: 5 new games a minute and 5 at once, 40 new tutorials a minute, 10 links a minute that lead nowhere, 100 connections for all of them together, and they leave the game after 5 minutes without doing anything. Everyone has at most 40 connections from one address, because everyone at a party can share one, and about 100 messages a second, and loses their place about 40 seconds after their browser stops answering. When a Cloudflare tunnel runs on the same computer as the server, the `CF-Connecting-IP` header tells visitors apart. Visitors through any other proxy count as one, unless the setting `VisitorHeader` names the header that has their address. Only set it where every visitor has to come through that proxy, because anyone else could send the header too. The numbers are in `server/Visitors.cs` and `server/PlayerConnection.cs`.

The page may only load things from its own server, and other websites can't show it in a frame. The rules are in `server/SecurityHeaders.cs`. They also block scripts and styles written inside the page, so keep those in files.

### Logging in with Google or Facebook

Nobody has to log in. Those who do get their name, color, help, hero, sound and choices for new games back on any computer or phone, and statistics of their matches, which only they can see. A login is only offered when the server has its two settings, and over https or on your own computer:

| Setting | Where it comes from |
| --- | --- |
| `GoogleId`, `GoogleSecret` | An OAuth client of the type "Web application" in the [Google Cloud console](https://console.cloud.google.com/auth/clients) |
| `FacebookId`, `FacebookSecret` | The App ID and App secret of an app with Facebook Login, on [Meta for Developers](https://developers.facebook.com/apps) |

Both also want to know where they may send people back: `https://NAME.fly.dev/login/google/done` and `https://NAME.fly.dev/login/facebook/done`. For your own computer it is `http://localhost:3000/login/google/done`. The page about privacy that they ask for is `/privacy-policy`, and how to delete your data is at `/privacy-policy#delete`. The older address `/privacy.html` works too. That page, `client/public/privacy.html`, is written for asteroids2026.fly.dev, so change who runs the game, where the server is and how to get in touch if you run your own. Update it, and its date, whenever the game saves something new.

On Fly.io, add the settings under **Secrets**, like the owner password below. Never write a secret in a file in this folder, because everyone can read those on GitHub.

`accounts.json`, beside the high scores, has a random id, the user number at Google or Facebook and the settings and statistics of each player. A match counts once it has begun, also for those who leave early. Statistics start with the first match after logging in, and are deleted with the account. Real names and mail addresses aren't saved. The folder `keys` there locks the cookies, so without it everyone has to log in again. Google and Facebook accounts of the same person count as two. The code is in `server/Logins.cs`, `server/Accounts.cs`, `server/PlayerStatistics.cs`, `client/src/account.ts` and `client/src/statistics.ts`.

### Running it on Fly.io

`Dockerfile` and `fly.toml` are ready for [Fly.io](https://fly.io): one small machine in Frankfurt, which sleeps when nobody is connected and wakes up when somebody opens the page. Give the app a name when you create it, and the address becomes `https://NAME.fly.dev`. Nothing is published by itself.

- **Only one machine.** Games are in memory, so two machines would hide them from each other. The disk for the high scores keeps Fly at one. If you publish with `fly deploy`, add `--ha=false` to be sure.
- **A new version ends all games**, so publish when nobody plays.
- An open start screen stops asking for games when its tab is hidden, or after 10 minutes without a touch, so that it doesn't keep the machine awake.

To try the image on your own computer: `docker build -t asteroids .` and then `docker run -p 3000:3000 asteroids`.

## Change it

| Folder | What is in it |
| --- | --- |
| `server/Game/` | The rules: movement, wrapping, ships. No networking |
| `server/` | The list of games, the game loop, connections, and serving the page |
| `server.tests/` | Tests for the rules |
| `client/` | The browser part: drawing, keyboard, smoothing |
| `testcases/` | Examples that the C# and TypeScript code for wrapping and flying must both pass |

World sizes are in `server/Game/WorldSize.cs`. Speed, turning and drag are constants at the top of `server/Game/Ship.cs`. What makes which sound is in `client/src/sound.ts`, how computer ships fly and how good they are is in `server/Game/ComputerPilot.cs`, prices are in `server/Game/Shop.cs`, heroes in `server/Game/Hero.cs` and `client/src/heroes.ts`, weapons in `server/Game/Weapon.cs`, rock sizes, points and how often they leave something in `server/Game/Rock.cs`, and bounce and crash damage in `server/Game/Collisions.cs`.

The browser part needs [Node.js](https://nodejs.org) 22.18 or later, but only when you change it:

```
cd client
npm install
npm run dev      # http://localhost:5173, reloads as you edit; the server must be running too
npm run build    # updates the page that the server serves, in server/wwwroot
```

The built page is committed, so playing doesn't require Node.js. Run `npm run build` before committing a browser change.

Tests: `dotnet test` in the main folder and `npm test` in `client`. GitHub runs both for every pull request and every change to main, and checks that the built page is up to date (`.github/workflows/tests.yml`).

## Waves

A new wave of rocks comes every minute, or sooner when all rocks are gone. Small arrows point to the last five.

## Hermit Station

At minute 3 a space station that belongs to no team arrives, equally far from both bases, after a warning of 30 seconds. A yellow lamp at the edge of the screen points to it. It leaves everyone alone until somebody shoots at it or its Stingers. Then its lamp turns red, and it goes for that ship until it has been left in peace for 8 seconds.

![A ship attacks the Hermit Station, and three Stingers come after it](docs/hermit-station.jpg)

- **Shield and health:** shoot down the shield first, 900 on level 5, and then the health, 1500. On level 1 it has 60% of that. The shield grows back when nobody has hit the station for 10 seconds, but the health doesn't.
- **Defence:** two guns that run on a rail around it, and three Stingers, or two on level 1. Stingers are small fighters that circle the station and fly out at whoever attacks. They have 30 health and give 25 points, 10 experience and 5 coins. A new one launches 15 seconds after one is lost.
- **Reward:** two rare and three good power-ups and 80 coins, for whoever picks them up. Everyone who hit it in the last 30 seconds gets 200 experience, and the last hit gives 400 points.

It is not a monster, so Wilma can't whistle at it or charm it. Another one arrives 5 minutes after it was destroyed. Computer ships on level 1 leave it alone, and the others attack it when a teammate is near. The numbers are in `server/Game/Station.cs`, and the times in `server/Game/Match.cs`.

## Matches

A match starts with 15 seconds in your base and 30 coins for something small. Then you win by destroying the other team's base. Shots take its shield first, which is the outer ring, and then its health. Bases can't be damaged for the first 2 minutes. Each base has a gun that fires by itself at opponents inside the dotted circle, and at anyone who damages the base from farther away. It also breaks rocks that come close, and what they drop is for whoever picks it up. Rocks that get through damage the base, bigger ones more. Better guns, which hit harder and aim better, are sold in the shop, one step at a time. How well they aim follows the difficulty, but a ship that stands still is hit most of the time. New shield, up to 100%, and repairs for your own base are sold in the shop when it is damaged. Both take 30 seconds, and wait while the base is under attack. A damaged base burns, more below 75, 50 and 25% health, and while it is repaired there is a small worker at each fire who puts it out. They are sold until 12 minutes have passed, and after 15 minutes the base in the best shape wins. A new match starts by itself after the results, unless you press **Go to lobby** there, which takes you back to the start screen. The others play on, and a computer takes over your ship.

The ten best scores of players on each level are listed on the start screen, and those on the same level after each match. A game without computer ships counts as level 1. If the first player changes the level or the computer ships during a match, the easiest setting counts. Scores from when there were only easy, moderate and hard are on level 1, 3 and 5. The face beside a name is the hero that the score was made with. Older scores don't have one. The logo of Google or Facebook shows that the player had logged in. Names without one were only typed in. The scores are saved in `Asteroids/highscores.json` in your local application data folder (`%LOCALAPPDATA%` on Windows), so they survive restarts and updates. Delete the file to clear the lists, or set `"HighScores"` in `server/appsettings.json` to another path.

### Compare the heroes

**Compare the heroes** below the high scores opens `/statistics.html`. It shows the average score, the share of matches won, the best score and more for each hero, for players or computer ships and for each level, to see whether the heroes are balanced. Those who have logged in also see their own numbers for each hero there, and their latest 30 matches.

A ship counts in the comparison if it was there for at least half the match and until the end, and did something. A ship that a computer took over from a player doesn't count. The totals are in `heroes.json`, beside the high scores, without anything about who played. Delete that file to start again, for example after changing what a hero can do. The code is in `server/HeroStatistics.cs` and `client/src/statistics-page.ts`.

### Delete one high score

1. Open the start screen with `/?owner` at the end of the address: http://localhost:3000/?owner on your own computer.
2. Press × beside the score, and then **Delete**. It can't be undone.

On the computer that runs the game, that is all. From any other computer, and for a game on the internet, it asks for the owner password. Until you have chosen one, nobody can delete scores from there. For Fly.io, open your app on [fly.io](https://fly.io/dashboard), go to **Secrets**, and add one with the name `OwnerPassword` and a password of at least 12 characters that you use nowhere else. It counts once the app has been deployed again. Never write it in a file in this folder, because everyone can read those on GitHub. After 5 wrong passwords in a minute, that address has to wait. The code is in `server/Owner.cs`.

If everyone is on the same team, you protect your base from the rocks instead. To try other times, add for example `"Match": { "BaseSafe": 30, "Length": 300 }` to `server/appsettings.json`. The names are in `server/Game/Match.cs`, and how strong a base is in `server/Game/HomeBase.cs`.

## Sound

Press M or the speaker in the bottom right corner to turn the sound on or off, and use "Game" for the volumes and the music. Only the window in front makes sound. [CREDITS.md](CREDITS.md) says where the sounds come from.

## License

[MIT](LICENSE)
