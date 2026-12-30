<div align="center">

# 🌴 GTA VI-Inspired HUD

**A GTA VI-style HUD and minimap for GTA V story mode on PC.**
Made by **Geckomacabre**. Version 2.6 adds GTA VI's character switcher, heists and police lights to the features from the [FiveM version](https://github.com/Geckomacabre/GTA-VI-UI-and-HUD-for-FiveM).

### [⬇️ Download the latest version](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/latest)

[![VirusTotal: 2.8.2 Legacy, 0/63 detections](https://img.shields.io/badge/VirusTotal_2.8.2_Legacy-0%2F63_clean-brightgreen?logo=virustotal&logoColor=white)](https://www.virustotal.com/gui/file/72b8fe300bd99978756def3711dd5afe4bd5a3b65bd4aee9e4c8fdf97f250835)
[![VirusTotal: 2.8.2 Enhanced, 0/67 detections](https://img.shields.io/badge/VirusTotal_2.8.2_Enhanced-0%2F67_clean-brightgreen?logo=virustotal&logoColor=white)](https://www.virustotal.com/gui/file/b3b5bf36b72bde7af6eafc2f57d380491d50943f2789ec870b2ac85bd0b9d468)

### [💬 Support Discord](https://discord.gg/geckomacabre)

</div>

> [!IMPORTANT]
> ### 💬 Need help? Join our support Discord
> **[discord.gg/geckomacabre](https://discord.gg/geckomacabre)**, or a [GitHub issue](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/issues).

> [!WARNING]
> ### 🌐 English only
> The HUD is made and tested with GTA V set to **English**, and English is the only language we support.
> In other languages some text can show up as empty boxes, and switching characters has been reported to crash.
> Please set GTA V's language to **English** in your game launcher's settings for GTA V before you play.

> [!NOTE]
> **3.0 is a beta.** The newest download is **3.0 beta 14**. If something breaks, tell us on the [Discord](https://discord.gg/geckomacabre); the last finished version, [2.8.2](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/tag/v2.8.2), is still there.
> The files in this repository are beta 15, which is up as a [test build](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/tag/v3.0.0-beta15) and has not been played yet. What is new is in the [changelog](CHANGELOG.md).

> [!TIP]
> ## 🔄 Updating? Just one file
> **Already have 2.5.1 or newer?** Install the new HUD package over the old one, the same way as before:
> - **Legacy:** `GTA-VI-Inspired-HUD-3.0.0-beta14-Legacy.oiv` with OpenIV, to the **mods folder**.
> - **Enhanced:** `GTA-VI-Inspired-HUD-3.0.0-beta14-Enhanced.oiv` with the OIV Package Installer.
>
> **No more RegisterPatch:** the HUD package now switches its own packs on, so there's nothing else to install.
>
> **Game in Program Files?** Right-click OpenIV or the OIV Package Installer (`CodeWalker.OIVInstaller.exe`) →
> **Run as administrator** before you install, or the old files can stay in place.
>
> The number in the file name is the version, so you can always tell which one you have.
>
> **No need to reinstall** Script Hook V, Script Hook V .NET, OpenIV or OpenRPF.
>
> - **Your progress stays.** From 3.0.0 beta test 4 it lives in `Documents\Rockstar Games\GTA V\GTA VI HUD` (Enhanced: `GTAV Enhanced\GTA VI HUD`), outside the game folder, and the package never touches it.
> - **Coming from 2.8.2 or older?** If you changed any settings, note them down first. From 3.0 on they survive updates.
> - **NaturalVision Enhanced users:** after updating, copy the `vihud`, `vihudfonts`, `vihudanims` and `vihudweapons` folders from `mods\update\x64\dlcpacks` into `onigiri\dlcpacks` (replace the old ones). NVE's `onigiri\common\data\dlclist.xml` needs all four lines, `<Item>dlcpacks:/vihud/</Item>`, `<Item>dlcpacks:/vihudfonts/</Item>`, `<Item>dlcpacks:/vihudanims/</Item>` and `<Item>dlcpacks:/vihudweapons/</Item>`, just above the closing `</Paths>` at the bottom of the file (not under `<Paths>` at the top). [Optional: NaturalVision Enhanced](INSTALL-ENHANCED.md#optional-naturalvision-enhanced) in the Enhanced guide shows each step.
>
> Coming from **2.5.0 or older**? Install the HUD package.

> **Disclaimer:** fan-made and inspired by GTA VI. Not affiliated with Rockstar Games or Take-Two.
> Some HUD art is taken from Rockstar's official GTA VI media
> ([rockstargames.com/vi/media](https://www.rockstargames.com/VI/media)) and belongs to Rockstar Games.
> No GTA VI game files are included.

---

## 📸 Screenshots

![A night chase with the GTA VI police lights](screenshots/police-lights.jpg)
<sub>A night chase: the GTA VI police lights, the stars at the top right and the 3D minimap gone red.</sub>

<table>
<tr>
<td width="50%"><img src="screenshots/day-drive.jpg" alt="Driving downtown"><br><sub>Downtown, with the 3D minimap at the bottom left.</sub></td>
<td width="50%"><img src="screenshots/sunset-drive.jpg" alt="Vespucci Beach at sunset"><br><sub>Vespucci Beach at golden hour.</sub></td>
</tr>
<tr>
<td><img src="screenshots/wanted.jpg" alt="Wanted"><br><sub>Wanted: GTA VI's stars and "the cops are searching for you".</sub></td>
<td><img src="screenshots/minimap.jpg" alt="The 3D minimap"><br><sub>The 3D minimap up close, and red while you're wanted.</sub></td>
</tr>
<tr>
<td><img src="screenshots/loading-screen.jpg" alt="Loading screen"><br><sub>The GTA VI loading screens with Rockstar's Vice City pictures.</sub></td>
<td><img src="screenshots/landing-page.jpg" alt="Landing page"><br><sub>The start screen on GTA V Legacy.</sub></td>
</tr>
</table>

![BuckMe and the wallet](screenshots/money-row.jpg)
<sub>BuckMe (your bank) and your wallet at the top right. An empty one turns grey.</sub>

---

## 🆕 New in 3.0 (beta)

- **GTA VI's pause menu and pause map,** with a 3D map.
- **HUD OPTIONS (F9)** has every setting, so each part can be changed or switched off in the game.
- **Your settings and progress survive updates** from here on.
- **Many fixes** for notifications, the camera, the phone, shops, the police and the minimap.
- Everything, beta by beta, is in the [changelog](CHANGELOG.md).

## 🆕 New in 2.8.2

- **Fixed: a crash a few seconds after loading in**, and one when **On Demand** starts your first song. The new
  `ViPreload.asi` goes next to `ViMinimap.asi`.
- **Fixed: a crash when GTA reloads the game**, as when you leave a mission replay or load a save.
- **Fixed: a second, empty minimap in story missions.** GTA's own radar can't come back over the HUD's any more.
- **Fixed:** replaying a mission from the pause menu loaded forever, the minimap could stay gone after a long loading
  screen, dealership cars stood in mission scenes at Simeon's, and on Legacy cars got softer with every reload.
- **Dive shops.** Buy scuba gear ($1,500) at a marina (the diver on the map), then **DIVE** in deep water takes you
  under, in the game's own scuba gear.
- **WASTED looks like GTA VI's**: its grey word and size, its low camera and dark edges, and its ending, the word
  turning red on black.
- The bank and Vangelico icons can come off the map: `GTA6Hud.ini` `[Heists] MapBlips = False`.

## 🆕 New in 2.8.1

- **The slim jim is a weapon too.** Once you own a slim jim it's also on the weapon wheel's **MELEE** ring: he swings
  it with the crowbar's moves, about as hard as a punch. The door prompt's **SLIM JIM** works as before.
- **Fixed:** the key cloner's third hit, where the pink window was hidden under the fill (thanks to **ilie_deviza**).
- The cloned key's dial-up is quieter.

## 🆕 New in 2.8.0

- **Sit anywhere.** Stand still facing a bench, a low wall, a ledge or a drop and **SIT** comes up (**E**): on a bench
  or a chair you sit on its seat, as the game's own people do. A wall taller than you gives **LEAN**. **E** again or walking off gets you up.
- **People walking their dogs.** Now and then a big dog poops and its owner bags it, or leaves it there. Punch an
  owner and the bag drops: pick it up and throw it. It's a new weapon, the **Poo Bag**.
- **Hostages in bank and Vangelico robberies.** Aim at a customer or teller and hold **E**: the Fleecas now have
  tellers and customers. The police outside wait longer for each one. You can let one go, or hold one in front of
  you as a human shield.
- **The robbery drill works,** as GTA Online's Fleeca drill: mouse forward pushes the bit, the left button spins it.
  Fleeca vault doors swing open once drilled, and Pacific Standard's gates are locked until you drill them.
- **BuckMe is your character's own bank account.** Wallet and BuckMe together are the game's own money, kept in
  your save: each character has his own, and a save you don't keep takes it back.
- **The mouse steers the weapon wheel,** as in GTA V: hold **Tab** and nudge the mouse toward a weapon.
- **On Demand shuffles your music,** every song once before any comes round again.
- **Cloned keys dial up.** A car you cloned the key of plays the key cloner's dial-up as you get in and out.
- **Calmer police and streets.** The police lights only show while you're wanted, the stars stop flickering in a
  chase, patrols no longer park for hours, and gangs and muggers come for you less often.
- **Fixed:** a freeze when On Demand started a song, weapons vanishing from car trunks, Enhanced's washed-out notifications, the clothes shop's dark edges
  over its menu, and an update that didn't take effect (the HUD now fixes that itself; restart once when it says).

## 🆕 New in 2.7.3

- **Enhanced: no crash when you take the pump's nozzle.** The first one of a session could close the game.
- **E works again at the game's own prompts.** In 2.7.2, on foot, E did nothing at wardrobes, barbers, Ammu-Nation,
  the gym or prompts in missions: the pump's nozzle was taking it.
- **The gym, fixed.** Bench press at Muscle Beach: you lie on the bench with the barbell and press. Chin-ups hang
  from the right bar, facing it. Push-ups and sit-ups keep going, and every rep you do counts, as you do it.
- **No old minimap fighting the new one.** Installing removes an older minimap plugin, left from an earlier install
  or another 3D minimap mod, that drew over the HUD's and made its icons flicker.

## 🆕 New in 2.7.2

- **Fill up with the pump's nozzle, as in FiveM.** On foot at a gas station, **E** at a pump takes the nozzle, on a
  hose. **E** at your car's fuel cap puts it in, and the tank fills while you pay as it goes in. The SERVICES menu
  still works from the car. `FuelNozzle` in `ViExtras.ini` turns it off.
- **Minimap icons stay up when you get close.** Shops and other places no longer vanish behind their own building.
- **One pink marker for a mission.** The pink circle sits on the objective, and GTA's yellow mission blips are drawn
  pink. Waypoints stay teal.
- **Legacy: notifications clear of the minimap.** They hang at the left, where the wanted box goes, as on
  Enhanced, instead of under the 3D map.

## 🆕 New in 2.7.1

- **A livelier minimap, as in the FiveM version.** It shows on foot, with **stamina rings** while you sprint, the city
  falling away below you on a roof, the GPS route on foot, lane lines, haze, and a gradual dusk and dawn.
  `MiniMap.settings` has a switch for each.
- **Maps for world map mods.** With a map mod's pictures in `scripts\ViMap`, the minimap and the pause map match the
  world you're in. Thanks to **GAVRA**.
- **Shotguns and rifles get their own crosshair**, as in the original HUD: brackets for shotguns, and a dot that opens
  into a ring while you fire for rifles, SMGs and machine guns.
- **BuckMe pays too**, at Leonida Customs and at story mode's businesses for sale.
- **An uninstaller** for each edition, in `extras/`.
- Everything else is in the **[changelog](CHANGELOG.md)**.

## 🆕 New in 2.7

- **Key cloning.** At a locked car's door, **CLONE KEY** (**E**, Square on a controller) is a timing game on the
  ring: press while the dot is in the pink window, three times. It's the quiet way into a car with an immobiliser.
  You always have a key cloner, as in GTA VI (`GTA6Hud.ini` `[KeyCloner] AlwaysOwned`).
- **The slim jim plays like the FiveM version.** Press once, then drag (or push the right stick) left all the way
  and the door opens. Right all the way is the trap that sets the alarm off. Your character steps up and works a real
  strip into the window while you do it.
- **POLICE LIGHTS can go to 0%** in HUD OPTIONS (hold **V**).
- **Controller buttons that work:** the ATM, the hoop, the key cloner, drinks, SCAN and DIVE take the button they show.
- **One SMASH WINDOW** at a locked car, without the extra F marker over it.
- **Masks are masks:** Michael's, Franklin's and Trevor's MASKS row has only their real masks now, no bags.
- **The crosshair switch works** under `[Crosshair]` in `ViExtras.ini` too.
- **Shops are back on the pause map**, and **Jason gets the GTA VI clothes shop**.
- Everything else is in the **[changelog](CHANGELOG.md)**.

## 🆕 New in 2.6

- **GTA VI's character switcher.** Hold **Left Alt** and the characters are a row of cards, as in GTA VI: Michael,
  Franklin and Trevor, then **Jason ♥ Lucia**, each with their honor face under the card.
- **Jason on the character wheel**, next to Lucia. Neither model is included: see below for where to get them.
- **Heists.** Case and rob the **Fleeca banks**, **Pacific Standard** and **Vangelico**, then lose the police
  and stash the bag to get paid. Vangelico is open outside the story too.
- **GTA VI's police lights and police arrow**, rebuilt frame by frame from the chase in the GTA VI trailer, and
  **GTA VI's wanted box**, with the tells the police have on you (your outfit, face, plate, gun or a camera).
- **Carry every weapon, as in GTA V.** It's a switch: **CARRY ALL WEAPONS** in HUD OPTIONS (hold **V**), on by default.
  Switch it off for the original limit (2 pistols, 2 long guns, 1 thrown weapon and 1 other). While it's on, **Left / Right**
  on the weapon wheel step through the weapons of a kind.
- **One file to install:** no more RegisterPatch.
- **A game in Program Files gets fixed** with one Windows prompt, so the HUD can save its settings.
- **LSPDFR:** while you're on duty, no character switching, witnesses or wanted level.
- **Lucia is no longer included:** her model is someone else's paid work. Her switching and wardrobe stay in for
  a Lucia model of your own.
- **Smoother frame times**, and a long list of fixes: all of it is in the **[changelog](CHANGELOG.md)**.

---

## 🚀 Install in 3 steps

> ⚡ **Never modded GTA?** The **[Quick start](QUICK-START.md)** is the whole install on one short page.

**1. Which GTA V do you have?** Open your GTA V folder and look:

| You see this file | You have | Your guide |
| :--- | :--- | :--- |
| `GTA5.exe` | **Legacy** | 👉 **[Legacy guide](INSTALL-LEGACY.md)** |
| `GTA5_Enhanced.exe` | **Enhanced** | 👉 **[Enhanced guide](INSTALL-ENHANCED.md)** |

🌐 The guides in other languages: **Legacy** [한국어](Guides-Multi-Language/INSTALL-LEGACY.ko.md) · [Español](Guides-Multi-Language/INSTALL-LEGACY.es.md) · [Português (Brasil)](Guides-Multi-Language/INSTALL-LEGACY.pt-BR.md) · [Italiano](Guides-Multi-Language/INSTALL-LEGACY.it.md) · **Enhanced** [한국어](Guides-Multi-Language/INSTALL-ENHANCED.ko.md) · [Español](Guides-Multi-Language/INSTALL-ENHANCED.es.md) · [Português (Brasil)](Guides-Multi-Language/INSTALL-ENHANCED.pt-BR.md) · [Italiano](Guides-Multi-Language/INSTALL-ENHANCED.it.md)

**2. Download 1 file** from the [latest release](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/releases/latest):
the `.oiv` with your version's name (Legacy **or** Enhanced).

Want to play as **Lucia**? She isn't included: her model is someone else's paid work. Get her from her creator,
**[Lucia Caminos on Patreon](https://www.patreon.com/u10507693/posts/lucia-caminos-6-170646256)** or **[MP Jason & Lucia V](https://www.gta5-mods.com/player/mp-jason-lucia-v)** on gta5-mods.com, or use another Lucia model: your install guide's "Optional: Lucia" section puts her in the game, with the **Lucia kit**. For Jason, get **[Jason Duval](https://www.patreon.com/u10507693/posts/jason-duval-from-168652433)** from the same creator, or **[Jason Duval character from GTA VI](https://mod-hub.net/mod/personazh-jason-duval-z-gta-vi-dlya-gta-5/?lang=en)** on mod-hub.net. Your install guide's "Optional: Jason" section puts him in the game, with the **Jason kit**.

**3. Follow your guide.** It's written for people who've never modded GTA. Only follow the guide for
**your** version: mixing them up crashes the game.

**Want it off again?** Install the uninstaller the same way: **[Legacy](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Uninstall-Legacy.oiv)**
or **[Enhanced](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Uninstall-Enhanced.oiv)**.
It takes off only the HUD, and keeps your progress and your other mods. "How to remove the mod" in your guide has the details.
The VI loading screens have their own: **[Legacy](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Uninstall-LoadingScreens-Legacy.oiv)**
or **[Enhanced](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Uninstall-LoadingScreens-Enhanced.oiv)**. They put the game's own back.

---

## 🎮 Controls

| To do this | Press |
| :--- | :--- |
| HUD settings | Hold **V** (controller: hold the camera button). Greet / antagonize, spin-outs and the VI radio wheel switch on and off here too |
| Switch character | Hold **Left Alt** (controller: hold **D-pad Right**, then press **RB**), pick with **Q / E** or **Left / Right** (controller: **LB / RB**), let go to switch. Jason and Lucia need their models *(not included: see above)* |
| Minimap | Get in a car (it also shows when you're wanted) |
| Radio | Hold GTA's radio button in a car (**Q**; controller: **D-pad Left**). **O** mutes it (controller: click the right stick while the wheel is open) |
| Your own music (On Demand) | In the radio wheel, press **Down** (controller: right stick down). **Left / Right** (right stick) switch between your stations (each folder in `CustomMusic` is one), the **mouse wheel** (D-pad Right / Up) changes the song, **Up** goes back to the radio |
| Scuba diving | Buy scuba gear at a dive shop (the diver on the map). Swimming over deep water, press **H** (controller: **Square**) at **DIVE** |
| Nitrous | Hold **Left Shift** (controller: **X** / **Square**) in a car with a bottle |
| Fill up at a gas station | On foot, **E** at a pump takes the nozzle, **E** at the car's fuel cap puts it in. Or stop at a pump in the car and hold **E** for SERVICES |
| Mod your car | Drive into a **Los Santos Customs** garage and stop. Hold **Backspace** (or **B**) 2 s to leave from anywhere |
| Crouch | **Left Ctrl** twice |
| Lie down / crawl | **Right Ctrl**, then **W / S** |
| Binoculars | Hold **Tab** (weapon wheel), let go on the binoculars |
| Pick between weapons of a kind | With **CARRY ALL WEAPONS** on (HUD settings), **Left / Right** on the weapon wheel's **WEAPONS** page (D-pad, arrow keys or the mouse wheel) |
| Rob a bank or Vangelico | Case it first: walk round without aiming and look at each camera and guard until its ring fills. Then pull a gun |
| Surrender (with stars) | Look at a cop and hold **E** |
| Skills | **K** |
| Push-ups / sit-ups | **N** / **Shift + N** |
| Greet / antagonize someone | **Y** / **U** |

🙋 **Rather not greet people?** Set `GreetAndAntagonize = False` under `[Switches]`, at the top of
`scripts\ViExtras.ini`, and the Greet / Antagonize prompt stays off. Every feature has a plain True / False switch
there, and `GTA6Hud.ini` opens with GTA6Hud's.

🎵 **Music:** none is included. Put your own `.mp3` files in `scripts\Hud\Radio\CustomMusic` and pick **On Demand** in
the radio wheel: each subfolder becomes a station of its own. Chase music goes in `scripts\Hud\Music`.

---

## ✨ What's in it

- A **GTA VI-style HUD** and a **3D minimap** with teal waypoint and pink mission routes
- **GTA VI's character switcher**, with room for **Jason** and **Lucia** next to Michael, Franklin and Trevor (their models
  aren't included)
- **Wanted stars** and **GTA VI's wanted box**, which tells you what the police know, plus **GTA VI's police lights** at
  the screen edge and its **police arrow**
- **Heists:** case and rob the Fleeca banks, Pacific Standard and Vangelico
- **Police with stun guns:** they only shoot to kill when you're armed at 3+ stars. Otherwise they tase and arrest you,
  or arrest you when you stand still, unarmed. Hold **E** near a cop to surrender
- A **radio wheel** with station logos, the song and artist, and **On Demand** for your own music
- **WASTED / BUSTED** screens, a **crash cam** and **binoculars**
- **Leonida Customs**: a full mod shop with nitrous
- **Fuel**: cars burn it, and you fill up at the pump with its nozzle, as in FiveM
- **Honor**, **skills**, a **gym**, and people who **remember you**
- **Sell what you steal:** cars at the **scrap and auto yards marked on the map**, and the bag of stolen goods to the
  **fences marked there** (green icons)
- **Crouch and crawl**, a **crosshair with kill marks**, **Focus**, and a switch to **carry every weapon**

Everything that changed, version by version: **[changelog](CHANGELOG.md)**.

### 🔊 Recommended with it

- **[DeathVI SFX](https://www.gta5-mods.com/misc/deathvi-sfx)** by **ZennoxTheModder** (Legacy and Enhanced): GTA VI's death
  sound in place of GTA V's, to go with the HUD's GTA VI-style WASTED screen. It replaces two of the game's sound files
  (`frontend.awc` in `RESIDENT.rpf` and `offmission_wasted.awc` in `SCRIPT.rpf`), which the HUD doesn't change, so it
  doesn't matter which you install first. It's a separate mod: get it from its page and follow its own install steps.

---

## ⚠️ Known bugs (being fixed)

- The minimap's waypoint route can look shaky.
- **NaturalVision Enhanced**, **Lively World Expansion**, **Central Real-Life Traffic / Environment** and **AuraV-Lite** users: follow their "Optional" sections in the [Enhanced guide](INSTALL-ENHANCED.md).

## 🆘 Something wrong?

Each install guide ends with a **"Something went wrong?"** section. Still stuck? Ask in
**[our support Discord](https://discord.gg/geckomacabre)**, the one for this version, or [open an issue](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/issues) and attach these files
from your game folder: `ScriptHookVDotNet.log`, `scripts\GTA6Hud.error.log` and `scripts\ViExtras.log`.

**Crash or black screen while loading?** Take the `vihudweapons` line out of `dlclist.xml` (or delete the `vihudweapons` folder in `x64\dlcpacks`): the HUD keeps working, only the Slim Jim and Poo Bag weapons go. The guide's "Something went wrong?" table has the steps.

---

## 🙏 Credits

- **FBICat**: the original HUD this mod started from (`GTA6Hud.dll`, released as "VI HUD", up to 2.1), with
  Lucia's character switching and wardrobe and the minimap additions.
- **moddims** (Discord `@moddims`): the original "GTA VI MiniMap (3D Buildings)" mod the minimap is built
  on, including `ViMinimap.asi`.
- **Project IV6**, a GTA IV version of this HUD: the camera of the city minimap and one of its colour sets
  (`CityColours`) follow its GPS map, [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/).
- **GAVRA** (Discord `@loodygawra`): the "VI map support" and its map pictures, which the minimap and pause
  map's support for world map mods (`[MapPictures]`) is built on.
- **molot** (Discord `@yourmolmolot`): the minimap icons in `scripts\Hud\Minimap` (shops, barbers, cars, fuel,
  the waypoint and the rest).
- **Grand Figma Kit VI**: the UI design kit behind the HUD art,
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- **[LemonUI](https://github.com/LemonUIbyLemon/LemonUI)** by Lemon (MIT), included as `scripts\LemonUI.SHVDN3.dll`.
- **2.5 ports:** from [GTA-VI-UI-and-HUD-for-FiveM](https://github.com/Geckomacabre/GTA-VI-UI-and-HUD-for-FiveM)
  by Geckomacabre, and the FiveM resources it builds on:
  - **Leonida Customs** after renzu_customs by Renzuzu (GPL-3).
  - **Crouch and crawl:** the script is ported from rpemotes' crouch / crawl by Mads (GPL-3). The animations
    themselves are Rockstar's own, from GTA V; the front crawl's leg motion is reworked from Rockstar's crawl.
  - **WASTED / BUSTED** from vi_wasted (GPL-3).
  - **Nitrous** from StreetKings.
  - **The fuel nozzle** after Toxic Scripts' Refueling Nozzle (the idea: the code is the HUD's own).
  - **NPC memory** from um_memory.
  - **The radio** after sej0bec's "VI Radio". Some station logos are from Logopedia; the stations are
    Rockstar Games' trademarks.
- **Anton** font by Vernon Adams (SIL Open Font License, `scripts\ViExtras\Radio\Anton-OFL.txt`).
- Runs on Script Hook V by Alexander Blade and Script Hook V .NET by crosire and contributors.

## License

Everything Geckomacabre made for this mod is under the [GTA VI-Inspired HUD License](LICENSE). In short:
- **Play it for free**, and make videos and streams with it.
- **Don't reupload it unchanged.** Link to this page instead.
- **Forks and modified versions can go anywhere**, as long as there's real work in them, they clearly say
  they're a fork, they credit Geckomacabre with a link back here, and nobody claims they made the whole thing.
- **Don't sell it** or put it behind a paywall.

Other people's work in it keeps its own terms (the full list is in [LICENSE](LICENSE)):
- The original VI HUD (`GTA6Hud.dll` and its art) is FBICat's work, shared here with their permission, for
  personal use. Rockstar's artwork belongs to Rockstar Games. Grand Figma Kit VI is under CC BY 4.0.
- `ViCustoms.dll`, `ViCrouch.dll` and `ViWasted.dll` are GPL-3. Their source is in `src\`, and the license
  ships next to them.
- The radio code is under the PolyForm Noncommercial License 1.0.0 (`scripts\ViExtras\Radio\LICENSE.md`).
- Sitting is ported from [dynamic-sit](https://github.com/invalid0190/dynamic-sit) by Invalid0190 (MIT,
  `scripts\ViExtras\Sit\LICENSE.md`).

<details>
<summary><b>🛠️ For modders: rebuilding the packages</b></summary>

`scripts\` and `ViMinimap.asi` in this repo are exactly what the packages install. The DLC packs are
too big for git, so they're only in the releases. Python 3.8+, no extra modules:

```bash
python tools/build_oiv.py legacy --dlcpacks path/to/legacy/dlcpacks --startscreen path/to/feed
python tools/build_oiv.py enhanced --dlcpacks path/to/gen9/dlcpacks --startscreen path/to/feed
```

The packages go into `build\`. The install script comes from `oiv\<edition>.xml`, and the pack registration
(`dlclist.xml` and the `gameconfig.xml` pools) from `oiv\register.xml`.

The 2.5 script files are built from `src\` (.NET Framework 4.8, `dotnet build -c Release`). Their art is
rendered from the FiveM version's pages (`tools\render_fivem_art.py`) and packed into the `vihudfonts`
pack's texture dictionaries (`tools\build_txd.py`).

</details>
