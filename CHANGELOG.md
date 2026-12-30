# Changelog

This is a list of what's new and fixed in the GTA VI-Inspired HUD for GTA V single player.

Newest first. A "beta test" is posted on the Discord for testers before it reaches the Releases page.

> [!IMPORTANT]
> ### 💬 Need help? Join our support Discord
> Questions or problems? Ask us here:
> **[discord.gg/geckomacabre](https://discord.gg/geckomacabre)**, or a [GitHub issue](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/issues).

## 3.0 beta 15 (in the works)

The first three fixes were seen in the game. The rest is built and checked outside the game.

### Fixed
- **Notifications: measured in the game this time.** Beta 14 worked out where the screen's edge is; now it's measured at fourteen screen shapes, and the cards were looked at on nine of them, 800x600 to ultrawide: none was cut off.
- **While you were wanted by day the minimap was one flat red or blue, with no roads.** The roads and buildings stand out on it now. `MiniMap.settings WantedRoads=0` for how it was.
- **The phone flashed up giant for a moment** when it was put away, or when a new message opened by itself. It was also too big on screens under 720 lines, and covered part of SELECT beside it. `ViExtras.ini [Phone] CleanHandOver`.
- **The HUD could stand still for up to two seconds near a restricted area,** while it waited for the guards. They appear a moment later now and nothing waits. `GTA6Hud.ini [Performance] GuardsWithoutWait`.
- **The searches for gas pumps and basketball hoops near you all ran in one frame.** They run a piece at a time now, so they can't cause a hitch. `GTA6Hud.ini [Performance] SpreadScans`.
- **"Not registered" on the first start on a slower PC, though everything was installed.** The HUD waits up to a minute longer before it says so. `GTA6Hud.ini [Performance] PatientInstallCheck`.

### New
- **A new minimap: Los Santos in 3D.** Real building shapes, hills, parks, water and the Vespucci canals, by day and by night, with your route showing through the buildings in front of it. Your marker sits lower, so you see more of the road ahead. `MiniMap.settings CityMap=0` for the flat map; `CityCamera=0` for the old view. Colours, building height, shadows, outlines, haze, hills and quality have a line each, and changes show while you play.
- **The pause map has the same look,** flat and 3D. The Alamo Sea and the river are water on it now. `GTA6Hud.ini [PauseMap] CityStyle = False` for how it was.

## 3.0 beta 14 (27 December 2026)

Fixes for the reports from beta 11 and 13. Built and checked offline, not yet played. Set a switch to False for how it was, unless it says otherwise.

### Fixed
- **On a PC that writes decimals with a comma (German, Portuguese, Russian, Turkish and many more) the HUD read its settings wrong:** 0.35 became 35. That hit every decimal setting in ViExtras.ini, some in GTA6Hud.ini and the WASTED screen, so sizes, timings and distances were off. All of them are read right now, and crosshair values already saved wrong are put back.
- **Notifications ran off the right edge of the screen on some PCs, and under the phone.** GTA moves them with its own Safezone Size setting (Settings > Display) as well as the resolution, and the HUD only knew the resolution. It reads both now, so they stay on the screen at any size, 4:3 and 5:4 included. `ViExtras.ini [Minimap] FeedFitsScreen`.
- **Punching pulled the camera in and out.** With CAMERA on, the game counts a bare punch as aiming, so every one zoomed the camera. Aiming a gun still pulls in. `GTA6Hud.ini [Camera] PunchPullIn = True` for how it was.
- **Holding aim with bare hands cut the camera** when what you looked at left the middle of the screen. The small zoom eases in and out now and stays off in a fight. `GTA6Hud.ini [Camera] SmoothFocusZoom`.
- **Enhanced: opening Franklin's phone crashed the game.** Franklin has GTA's own phone there again while the cause is looked for. Michael's and Trevor's stay GTA VI's.
- **The mission with Chop: you couldn't switch to Chop.** The game's own character wheel comes up in that mission. `ViExtras.ini [Switcher] ChopMission`.
- **A body put in a pickup fell through the bed.** Put it down at the tail or beside the bed of a parked pickup and it lies in it. `GTA6Hud.ini [Bodies] PickupBeds`.
- **Cars lifted their wheels in fast turns.** They still lean. `GTA6Hud.ini [Driving] KeepWheelsDown`.
- **The minimap and a second money figure covered the store's snack menu.** `GTA6Hud.ini [Interactions] StoreHidesHud`.
- **"Bring a ... vehicle to enter ..." stayed on screen near a street race.** It shows for 8 seconds when you arrive and when you change vehicle. `GTA6Hud.ini [Races] MeetText = Brief`, `Always` or `Off`.
- **The duffle bag floated beside you.** It's moved onto your back. `ViExtras.ini [Inventory] BagOnBack`.
- **Shops lined up along the edge of the minimap.** They show inside the map only; one with a route to it stays on the edge. `MiniMap.settings ShopsAtEdge=1` for how it was.
- **3D pause map: the ground and roads could vanish.** The ground is drawn in smaller pieces and its picture is never given up on; if it isn't loaded the 2D map shows instead.

### New
- **The mouse wheel changes weapon on foot.** `GTA6Hud.ini [Wheel] ScrollOnFoot`.
- **ViExtras.log says which camera was on at a punch,** for anyone who still sees it move.

## 3.0 beta 13 (test build)

- **Headlights and character switching.** The headlight tap handler now finds the wheel's off switch. It stands down during pause and radio menus. The character switcher retries if the wheel loads late and checks the correct radio menu. See ViExtras.ini [WeaponWheel] HeadlightsOnTap, ReleaseTap and [Switcher] RetryBindings.
- **Shop controls.** GTA6Hud.ini [Menus] YieldToHelp leaves interaction to GTA while a help message is visible. NativeShopContext is an optional fallback that always skips the shop key override and hides wardrobe and locker prompts. IgnoreKeysWhileTyping filters remapped HUD keys during text entry.
- **Conversations.** ViExtras.ini [Memory] TalkDuringSearch allows civilian conversation with grey stars. UnarmedFocusOnly excludes gunfire and disabled attack inputs from punch detection. KeepSpeechRetries can retry a line even after every alternative was marked silent.
- **Vehicles.** GTA6Hud.ini [Trunk] FrontStorage moves the prompt, lid and camera to the front on the Adder and both 9F models. ViExtras.ini [Radio] KeepSeatStation restores the station if it changes when you move seats.
- **Status bars.** GTA6Hud.ini [Settings] SaveStatusBars applies the menu switch immediately and saves to Settings/StatusBars. [TopLeft] ClearHelpText hides the bars during GTA help.
- **Pause and ATM.** GTA6Hud.ini [Controller] PauseGlyphs uses the selected controller's button art for pause and map prompts. [Branding] BankBackdrop replaces the BuckMe backdrop in V mode.
- **Minimap.** MiniMap.settings RefreshWaypoint starts a fresh route when the destination moves. LimitBlue lets the chase or search colour take over after five seconds.

Restart after changing settings. False restores the previous behavior for new INI switches. NativeShopContext is off by default. Use 0 for the minimap switches.

## 3.0 beta 12 (test build)

All four switches are in ViExtras.ini. Set one to False to restore its beta 11 behavior.

- [Switcher] RespectHelp leaves a solo D-pad Right hold to GTA on foot when a help message is visible.
- [WeaponWheel] ReleaseTap lets GTA receive the headlight tap on the frame you release D-pad Right.
- [Memory] KeepSpeechRetries keeps trying alternate lines after eight logged misses. A new greeting cancels an older retry.
- [HudOptions] RespectTyping keeps the options menu closed during text entry.

## 3.0 beta 11 (13 December 2026)

Fixes from beta 9 and 10 testing. These are built and checked offline, not yet played: testing them is what this beta is for. Every one has its own switch (set it to False for how it was).

### Fixed
- **E (D-pad Right on a controller) did nothing at GTA's own spots:** tattoo parlours, barbers, the wardrobe at home, beds, the couch and TV, the bong, wine, the computer, golf, tennis. The HUD's pick-up prompts took the key away from the game the whole time you were on foot. They now take it only while one of their own prompts is on screen. `ViExtras.ini [Prompts] KeyOnlyAtPrompt`.
- **In clothes stores and barbers E could stay dead** where the HUD's wardrobe had nothing for your character: the HUD held GTA's shop off anyway. Now GTA's own shop opens wherever the HUD's wardrobe has nothing to show. `GTA6Hud.ini [Menus] ShopKeyWhenServed`.
- **Pausing while driving and opening the map stopped your car dead.** The 3D map holds the car still while it's on screen and let it go at a standstill. It now carries on at the speed it had. `GTA6Hud.ini [PauseMap] Map3DKeepSpeed`.
- **On keyboard, the Right arrow opened the weapon wheel while driving** (GitHub #52). In a vehicle that button now opens the wheel on a controller only; the keyboard keeps Tab. `GTA6Hud.ini [Wheel] VehicleOpenPadOnly`.
- **On an Xbox controller, held prompts turned into PlayStation buttons** (GitHub #50). They keep your buttons now. The pause menu and map prompts still use PlayStation art for the moment. `GTA6Hud.ini [Controller] PressedFollowsStyle`.
- **Controller, in a vehicle: D-pad Right + RB opened the character cards but picked nobody.** That RB now picks the next character straight away; let go of D-pad Right to switch. `ViExtras.ini [Switcher] PadVehicleRbSteps`.
- **Controller, in a vehicle: a quick tap of D-pad Right didn't switch the headlights** with the character cards on that button (the default). It does now. `ViExtras.ini [WeaponWheel] HeadlightsOnTap`.
- **You could wear two masks at once.** Putting one on takes the other off. `GTA6Hud.ini [Masks] OneAtATime`.
- **A locked car with its front window shot out still asked for a break-in.** It's open now: just get in. `GTA6Hud.ini [BreakIn] OpenWindowUnlocks`.
- **The slim jim and the key cloner were offered at the passenger door too.** They're at the driver's door only; the passenger door offers Smash Window. `GTA6Hud.ini [BreakIn] DriverDoorOnly`.
- **Staff in clothes stores, barbers, tattoo and mask shops didn't notice you emptying their till.** They do now. `GTA6Hud.ini [Robbery] ShopStaffNotice`.
- **Traffic variety repainted or tuned your own cars** (parked, or the one you took to a hangout). Cars you've driven, own or have modified, and your friends' cars, are left alone. `GTA6Hud.ini [Traffic] VarietyLeavesYourCars`.
- **Defuse was hard to get in a fight.** Hold aim and it comes up on someone fighting you even when they've stepped back or to the side, from the moment they swing. `ViExtras.ini [Memory] DefuseInFights`.
- **Holding aim while running up to someone put your fists up** and started a fight instead of a chat. Your fists stay down and the prompt comes up when you reach them; on a controller Circle / B no longer punches on the way. `ViExtras.ini [Memory] TalkWhileRunning`, `ApproachRange`.
- **Antagonizing someone again made them run.** Most people now square up, then fight; only timid people run. `ViExtras.ini [Memory] AntagonizeEndsInFight`.
- **Greet / Antagonize went missing after your fists had been up.** `ViExtras.ini [Memory] FistsUpIsNoFight`.
- **Franklin kept saying the same line.** You don't say the same greeting or insult twice in a row, and a line your character's voice hasn't got is swapped for one it has. `ViExtras.ini [Memory] PlayerLinesVary`.
- **Witnesses called the police for a light touch.** Walking into someone or nudging them with your car is no longer an assault; it takes a real hit. `ViExtras.ini [Memory] AssaultMinDamage`.
- **Hiding near a cop counted as giving up,** and the stars came back when you moved. A cop has to see you now, and never while the stars flash. `ViExtras.ini [PoliceForce] GiveUpNeedsSight`.
- **While the stars flashed the police still headed for where you really were.** They now search where they last saw you until one sees you again. `ViExtras.ini [PoliceForce] HiddenFromBrain`.
- **RESET ALL SETTINGS looked like it did nothing.** It now says what it reset, and that F10 or a restart shows all of it. (Press the row twice: the second press confirms.)

### Changed
- **No Greet / Antagonize while you're wanted.** You can still talk down someone who's coming at you. `ViExtras.ini [Memory] TalkWhileWanted = True` brings it back.
- **The police take longer to reach the jewel store:** 80 seconds from the alarm instead of 55. `GTA6Hud.ini [Heists] JewelPoliceSeconds`.
- **HUD OPTIONS > Map has real on/off rows for the 3D pause map and the VI minimap.** The old "3D PAUSE MAP" row is renamed to what it does (high-detail tiles). In the inis: `GTA6Hud.ini [PauseMap] Map3DLive = False` and `MiniMap.settings Enabled=0`.

### New
- **Tap to crouch, hold for stealth** (off by default): `ViCrouch.ini [Crouch] TapHold = True`, `HoldMs`.
- **ViExtras.log records the minimap's setup once a session,** for reports of a map that draws wrong. `ViExtras.ini [Minimap] LogFacts`.

## 3.0 beta 10 (11 December 2026)

Fixes from beta 8 and 9 testing.

### Fixed
- **Dying, getting busted or giving up as Lucia or Jason crashed the game.** The HUD asked GTA for a native that doesn't exist (a typo in its hash), and Script Hook V stops the game when that happens. Now you come back as Lucia / Jason once you're back in control. `ViExtras.ini [Switcher] RespawnPutBack`.
- **With CAMERA on, pausing zoomed the camera out on foot.** It stays put now. `GTA6Hud.ini [Camera] PinWhilePaused`.
- **The You Tool shop looked broken** once you had the drill and the bolt cutters, or while you were wanted: it showed nothing at all. Now a notification says why there's nothing to buy. `GTA6Hud.ini [Heists] ToolShopNote`.
- **Driving with a controller, opening the weapon wheel switched the headlights.** D-pad Right is both: held, it now opens the wheel and leaves the lights alone; a quick tap switches the lights. `ViExtras.ini [WeaponWheel] HeadlightsOnTap`.
- **On a controller, pressing Square / X at a prompt also jumped** (opening a car's hood, a shop, a door): it's GTA's jump button on foot too. Jump now waits while one of the HUD's prompts is up. `ViExtras.ini [Prompts] NoJumpAtPrompt`.
- **Franklin said nothing when greeting or antagonizing, or on TAUNT.** His voice hasn't got some of the lines the HUD asked for. Greet and Antagonize now use only lines Michael, Franklin and Trevor all have, and anyone missing a line says the nearest one they have. `ViExtras.ini [Memory] PlayerLinesTheyHave`, `GTA6Hud.ini [Interactions] SayLinesTheyHave`.
- **Someone you'd antagonized could only be antagonized again,** and focusing them put your fists up. They now offer Defuse, and your fists stay down unless they're hitting you. `ViExtras.ini [Memory] DefuseWhenAngry`.
- **Some people never got the Greet / Antagonize prompt.** A table or bench in between no longer hides them, and the next person is tried. `ViExtras.ini [Memory] FocusPastProps`.
- **The camera jumped around punches while holding aim.** Each aim press is now decided once and stays that way. `ViExtras.ini [Memory] SteadyFocusAim`.

### New
- **Talk from a car** (off by default): stopped or slow, hold the vehicle's aim on someone to Greet or Antagonize. `ViExtras.ini [Memory] TalkFromVehicle`.

## 3.0 beta 9 (11 December 2026)

Fixes from beta 8 testing.

### Fixed
- **The cops only aimed and shouted, for ever, when you weren't armed.** On foot or sat in a car they surrounded you, yelled "Drop your weapon!" and "You're under arrest!", and never used their stun guns, even while you punched them down. The standoff when your stars go up (the time to give up) restarted the moment it ended, for as long as you hadn't fired a gun. It now happens once, then the cops use their stun guns and a hit arrests you. `ViExtras.ini [PoliceForce] OneStandoff`.
- **Boxed in, in a car, nothing happened.** Stun guns can't reach you in a car. Now, stopped in a car, unarmed, with a cop on foot close by for 3 seconds, you're arrested as if you'd given up, and the cop pulls you out. Driving off breaks it and your stars come back. `[PoliceForce] ArrestInCar`, `CarGiveUpSeconds`.
- **The green bandana didn't count as a mask** (police, witnesses, the MASK tile). Franklin's and Trevor's green bandanas, the story characters' ghost and blank heist masks and Trevor's ski mask now count. They're GTA V's own face masks in clothing slot 8, which the HUD never checked. `GTA6Hud.ini [Masks] Extra`.
- **Guns bought in the gun store could be gone after loading your save.** The HUD's store never asked GTA to save, so a quit or a crash before GTA's next save lost them. After you pay for a gun, ammo or a part, GTA now autosaves once you're outside, with no mission and no wanted level. `GTA6Hud.ini [Wheel] GunStoreAutosave`.

## 3.0 beta 8 (11 December 2026)

Bug fixes from beta 7 testing, and GTA VI's screen effects, made from GTA VI's own light movies.

### New
- **Police lights:** GTA VI's blue and red police glow at the side or bottom edge of the screen toward a siren that's after you. It grows as the siren closes in. `[PoliceLights] Shape = Movie`; `Round` and `Wide` are the older looks.
- **Police helicopters:** GTA VI's red and white helicopter glow along the top of the screen, moving toward a police helicopter that's after you. It works with the searchlight off. `[Switches] HeliGlow`.
- **Police alerted or closing in:**
  - An orange-red glow toward a witness phoning the police, or toward the cops on their way before they've seen you.
  - A blue glow toward the nearest cop that gets brighter as they get close.
  - These hand over to the police lights once a siren is near. `[Switches] AlertGlow`, `[AlertGlow]`.
- **Guards and restricted areas:** an amber glow toward an alerted security guard, or toward anyone alerted while you're somewhere you shouldn't be (Fort Zancudo, the prison, Humane Labs, the airport, the port). In those places, guards and soldiers are alerted when they see you, armed or not. `[Switches] GuardGlow`, `[ThreatRing] Glow`.

Each glow peeks in from the screen's edge, with most of it off screen (`[EdgeGlow] PoliceShow`, `Show`, `HeliShow`). The top edge is the helicopter's alone. The police, alert and guard glows use the sides and bottom; something straight ahead shows high on the sides. Each one can be switched off back to GTA V in ViExtras.ini.

### Changed
- **Threat ring (yellow arrows):** now drawn like the police arrow. Each starts white and fills yellow as the person keeps noticing you, and fills at once when they fight you. `[ThreatRing] FillSeconds`.

### Fixed
- **Stray ÂµÂµÂµ letters in help messages** with a button picture, such as "Press Home to open Rockstar Games". They showed in GTA's own messages drawn in the VI font.
- **Punching with nothing in your hands made the camera flicker** in close and back. Aim is now left alone for 2 seconds after a punch or a fist fight.
- **The wanted stars, police icons and ammo stayed on screen over the radio wheel** when the minimap hid. They now hide with it.
- **Jets and helicopters: Tab didn't switch the vehicle weapon on keyboard**, it opened the weapon wheel. In a vehicle with weapons Tab is the game's weapon switch again. `[Wheel] VehicleWeaponTab`.
- **Help messages saying "Hold" with no key**, such as the flying lesson's. The key is shown now. `[HelpText] KeyNames`.
- **Dropping one gun took all the ammo of that type** from the guns you kept. It now takes only its loaded clip when you keep another gun of that type. `[Wheel] DropOwnAmmo`.
- **The game could freeze on one frame** when you got a wanted level or crashed, with the sound still playing. The HUD's sounds no longer play on the game's own thread. `[Sfx] OffThread`.
- **Yellow arrows showed for people running scared.** They now show only for guards, cops, the witness phoning the police and anyone fighting you.

## 3.0 beta 7 (11 December 2026)

The seventh 3.0 beta, and the last one planned before 3.0: bug fixes only, nothing new. Everything in beta 6 is in it too.

**These fixes haven't been checked in game yet.** That's what this beta is for. Every fix with a setting next to it can be turned off with it.

Two settings are reset once, because the old value was the bug: `GTA6Hud.ini [Controller] Style` (now Auto) and `[Waink] ScanKey` (now I).

### Fixed: menus, settings and text

- **Settings you turned off coming back on** (the status bar and others). F9 HUD OPTIONS could write a second copy of a setting that won over the line you edited. Doubled settings are folded into one the next time the HUD loads. `[Settings] FixDuplicateKeys`.
- **Alt-Tab opens the VI pause menu,** not GTA's, and the VI pause no longer opens on top of a GTA menu such as the save screen. `[PauseMenu] AltTabGta`, `StandAside`.
- **Pausing with the phone up** opens the VI pause menu, and the phone hides while it's open. `[PauseMenu] PhonePause`.
- **Boxes instead of letters** in the pause menus, HUD and notifications in Russian, Ukrainian, Polish, Turkish, Czech and Romanian. Chinese, Japanese and Korean still need GTA's own pause movies (see the install guide).
- **HUD pictures missing** when the game folder's path has non-English letters. `[Settings] AsciiTextures`.
- **Controller button pictures** follow the pad you use (they were always PlayStation). `[Controller] Style`.
- **Pause map:** blips use GTA's colours, so story missions are coloured by character (`[PauseMap] BlipColours`), and the legend has an OTHER PLACES row for plain blips and other mods' blips (`LegendOtherBlips`).
- **Notifications** no longer flicker behind the phone or in vehicles, and fit on 16:10 screens.
- **The F10 reload key** can be changed. `[Settings] ReloadKey`.

### Fixed: controls

- **Character switch:** it follows GTA's own switch key binding, so moving that keeps trainers on F5 to F7 from opening, and RB pressed just before D-pad Right now counts. `[Switcher] SwitchKeyFollowsGame`, `PadRbFirst`.
- **E / D-pad Right at beds, shops and cinemas** with a melee weapon in hand, and E on the game's own talk prompts. `[Interactions] HelpBeforeThrow`, `[Interact] GameTalkPrompts`.
- **Dogs can be petted with E again.**
- **The open trunk prompt** shows as easily as the hood's. `[Trunk] PromptLikeHood`.
- **SURRENDER and other E prompts** no longer share a button, and the prompt stays while you stand still to give up. `[PoliceForce] SurrenderYieldsToPrompts`, `SurrenderWhileGivingUp`.
- **Greet / Antagonize:** one press no longer does two things. `[Memory] YieldToGta6HudConversations`.
- **Taking the phone out** no longer throws the slim jim. `[Interactions] NoThrowWithPhone`.
- **The radio** settles on a station when you scroll fast. `[Radio] SteadyFastScroll`.
- **The weapon wheel** opens on the last gun you held. `[Wheel] KeepChosen`.
- **WAiNK** only scans: the model, whether it's locked, whether it has a tracker. It never locks a car. Its key is I (R3 on a pad, only while there's a car to scan). Still off by default.

### Fixed: police and people

- **Police cars spawning inside each other, helicopters losing control, arrests that never end, people running into the water.** `[World] SafeEvents`.
- **Police tasing someone forever** while you're wanted. `[PoliceForce] OwnGunsForOthers`.
- **Six stars** no longer drop to five and back over and over. `[Search] NoBleedAtSixStars`.
- **Your own car** isn't reported as stolen.
- **Someone who attacks you first** counts as the aggressor. `[Memory] TurnedOnUsIsSelfDefence`.
- **Dead people** drop one gun, not a copy (`[World] OneGunPerBody`), and moving a body doesn't add blood pools (`[Bodies] OneBloodPool`).
- **LSPDFR:** no fights or extra dogs while you're on duty. `[DogWalkers] QuietOnLspdfrDuty`, `[Memory] NoFightsOnLspdfrDuty`.

### Fixed: money, loot and races

- **Robbery loot** stays with the character who took it, and an empty bag comes off your back. `[Inventory] LootStaysWithCharacter`, `BagGoesWhenStashed`.
- **The ATM** no longer says your wallet is full when it's empty. `[TopRight] AtmWalletLimit`.
- **Races:** the cars start facing the right way, and the route on the minimap follows the road. `[Races] GridOnStraight`, `FillRouteGaps`.

### Safer, cause not confirmed

- **Crashes:** safer code around the phone on Enhanced, the crash camera, the Wasted screen and Lucia's outfits. If it still crashes, please say Legacy or Enhanced and send `ScriptHookVDotNet.log`.
- **The setup check** tells you in game when the wrong edition's files are installed or the HUD's packs aren't loaded.

### Known

- NVE on Legacy, and Central Traffic 2.9.1 on Enhanced, crash for some players. No cause found yet; the install guides have things to try.
- Police can still drive badly and hit bystanders, and people can get into a lot of fights.
- Reported but not fixed, cause not found: a bandana not counting as a mask, bought guns missing after loading a save, the 2D and 3D pause maps not lining up.
- When reporting a bug, post Legacy or Enhanced, the first line of `scripts\ViExtras.log`, and a screenshot or clip.

## 3.0 beta 6 (5 December 2026)

The sixth 3.0 beta: fixes for most of beta 5's reports (the ones still open are under Known). Everything in beta 5 is in it too. The changes were checked in game on Legacy (3440x1440, and 1920x1080 for the notifications) before release, except where Known says otherwise.

A few settings are reset once to the new default, even if you had changed them, because the old value was the bug: `[Switcher] PadButton`, `Align`, `[Switches] PeopleFearPsychos`, `PoliceLights`, `[Memory] HoldAim` (ViExtras.ini), and `[Ultrawide] HudFrame`, `[Hud] Crosshair`, `[Reticle] Enabled` (GTA6Hud.ini). Set them again afterwards if you want your own value.

### Changed

- **Character switch on a controller: hold D-pad Right.** The cards pop up, RB / LB step through the characters, and letting go of D-pad Right switches. A tap on D-pad Right still does what it always did. In a vehicle it's D-pad Right + RB, because holding D-pad Right there opens the weapon wheel. `ViExtras.ini [Switcher] PadButton = DpadRight+RB` (DpadLeft+RB = beta 5's, DpadDown = GTA V's).
- **The character cards are back in the bottom right,** where 2.8.2 had them. `[Switcher] Align = Right` (Centre = beta 5's). GTA's own F1 / F2 Rockstar Editor hints no longer show over the cards.
- **Greet and Antagonize work like RDR2's focus.** Hold RMB (LT on a controller) while looking at someone: GREET and ANTAGONIZE show in the bottom right, and nothing is drawn over people anymore. With empty hands this no longer raises your fists. `[Memory] HoldAim`.
- **Ultrawide: the HUD uses the screen edges.** The minimap sits at the left edge and the notifications at the right edge, instead of a 16:9 frame in the middle. `GTA6Hud.ini [Ultrawide] HudFrame = Off` (Auto = beta 5's frame).
- **People on the street don't run from you for being Psycho or Irredeemable.** The criminal profile is for the police and the story, as in GTA VI. `[Switches] PeopleFearPsychos` (True = beta 5's).
- **The crosshair is 2.8.2's again,** and only one shows. GTA6Hud's VicePoint reticle was drawing a second one on top. The VI PISTOL RETICLE and VICEPOINT RETICLE rows are gone from F9 HUD OPTIONS.
- **Police lights at the edge of the screen are back on** when a siren is near (they'd been off since 3.0 alpha). `[Switches] PoliceLights`. The compass bar's blue / red flash stays.

### Fixed

- **The 3D pause map zoomed out was grey** with a few buildings round you and no land. The land now always draws at every zoom.
- **Notifications cut off at the right edge on 16:9 screens** (1920x1080, 1366x768 ...). Beta 4 and 5 both had it. They now sit fully on screen, and stop beside the phone when it's up, on 16:9 and ultrawide.
- **Jason's money:** while you play Jason, the HUD's wallet is his host character's (it was nobody's), and GTA's own store hold-up hands the store to the HUD's hold-up, which pays that wallet. Loose cash picked up off the ground still doesn't count for Jason or Lucia (GTA only pays Michael, Franklin and Trevor for those).

### Known

- Still open from beta 5's reports: the phone crashing the game for some players, surrendering going wrong, the duffle bag and robbery money following you to another character on a switch, and the 2D and 3D pause maps not lining up exactly. Clips and logs for these help a lot.
- Not tested in game yet: the character switch on a real controller (hold D-pad Right), a robbery paying out while playing Jason (his wallet is checked, a payout wasn't seen), and anything on Enhanced.
- Enhanced: the notification placement was measured on Legacy. If notifications sit wrong on Enhanced, please post a screenshot.
- When reporting a bug, post Legacy or Enhanced, the first line of `scripts\ViExtras.log` (it says the version), and a screenshot or clip.

## 3.0 beta 5 (5 December 2026)

The fifth 3.0 beta: the fixes for beta 4's reports, a 3D pause map, an equipment tile, and settings that survive updates. Everything in the betas below is in it too. Nothing here has been seen in game yet, so please report what you find.

### Added

- **A 3D pause map.** On the pause map, press V for the 3D view: buildings you can orbit, and rooms when you zoom in over them. It used to show only the last frozen game frame, because the paused game stops drawing. While the 3D view is up the game now runs underneath with time stopped, and you're frozen and safe. It pauses again when you leave the 3D view. The map still opens in 2D. `GTA6Hud.ini [PauseMap] Map3DLive` (True), `Map3DFreeze` (TimeScale; Pause = the old behaviour, no 3D), also in F9 HUD OPTIONS.
- **Settings survive updates.** Installing a new version no longer resets your ini files. The package's defaults now go to `scripts\Hud\Defaults\`, and your own changes are kept and merged with them. A default that changed in this version replaces yours only if you still had the old default. This covers GTA6Hud.ini, ViExtras.ini, ViCustoms.ini, ViCrouch.ini and ViWasted.ini. F9 > PACKS has RESET ALL SETTINGS (press twice within 5 s). Uninstalling never touches your saved settings.
- **An EQUIPMENT tile on the WEAPONS wheel.** The binoculars and the flashlight (once you own one) share one tile: left / right or the scroll picks one, letting go of the wheel uses it. The second binoculars on the ITEMS tab are gone. `GTA6Hud.ini [Wheel] EquipmentTile`, `EquipBinoculars`, `EquipFlashlight` (False = the old layout).
- **F9 HUD OPTIONS has every setting.** 99 more rows (258 in all) across HUD, MAP, PHONE, MENUS and GAMEPLAY, including the police search tip style, notifications beside the phone, the big phone, character cards, radio wheel, Greet and Antagonize, the 3D map and the Wasted and customs options. Debug keys and whole-system kill switches stay ini-only.
- **Hold V opens F9 HUD OPTIONS.** The old hold-V menu is gone. On a controller, holding Back no longer opens it, so it doesn't clash with GTA's Interaction Menu (`[SettingsMenu] PadHold`).
- **Minimap zoom-out button.** A quick tap of Z (or D-pad down) zooms the minimap out x2 for 2.5 s. Holding it does what it did before. `MiniMap.settings PeekZoomOut`.
- **A health line in ViExtras.log every 60 s** (memory, entity counts, blips, fps), which survives a crash. If your game crashes, please send `scripts\ViExtras.log`. `ViExtras.ini [SelfCheck]`.

### Changed

- **The title says GRAND THEFT AUTO V** on the pause menu, not VI.
- **The character switch shows every character,** not two at a time, and no longer cuts off notifications.
- **The pause map pans only when you click and drag, and only when zoomed in.** It no longer drifts as you move.
- **The pause map's top bar** (character, map, brief, progress) shows at every zoom level, and the help page's text wraps instead of running off the screen. The 2D / 3D prompt only shows when the 3D map is on.
- **The minimap is clearer by day:** 85 % opacity by day like 2.8.2, 50 % at night for the VI see-through look. `MiniMap.settings MapOpacity`, `MapOpacityNight`, also in F9.
- **The minimap indoors:** no more roof-height zoom on upper floors or hillside houses, and it zooms in x2 in rooms without a floor plan. `MiniMap.settings IndoorZoom`, `HeightIndoors`.
- **Notifications move left of the phone** when it's up, so it doesn't cover them. `ViExtras.ini [Minimap] FeedBesidePhone`.
- **"Crime reported" is a notification card** from Police, with its sound, not the old plain line under the stars. `GTA6Hud.ini [Police] CrimeReported = Feed | Text | Off`.
- **The police search tip is one notification** instead of the old 2.x box. `[Police] SearchTip = Feed | Box`.
- **The helicopter searchlight overlay is off by default.**
- **Phone:** the white body, and the broken app icons are fixed.
- **Shop prompts show within 2 m** of the shelf instead of 22 m, and fade in.
- **Shop shelf prompts hold steady** instead of jumping between spots and blurring (`[Consumables] ShelfPromptSteady`). The shopkeeper camera no longer ends up inside the counter or a wall (`ShopCameraClear`).
- **The waypoint clears within 15 m** of it, once you've been away from it. `GTA6Hud.ini [Map] WaypointClearRadius` (0 = GTA's own).
- **Slim jim:** when you can't use it, it says why (not bought yet, it costs $125; or the car has an electronic lock). `[SlimJim] GreyedReason`.
- **Key cloner:** smoother movement with the mouse and with A / D. `[KeyCloner]`.
- **A gun with no ammo says so.** After being busted (GTA empties your guns), EQUIP in the store says "No ammo: buy ammo" and the wheel shows "<gun>: no ammo" instead of claiming it's equipped. `[Wheel] NoAmmoNote`.
- **LSPDFR:** when LSPDFR is installed, the HUD's smart police turn themselves off so they don't fight LSPDFR over the same cops (this turned partners hostile). `[Police] SmartAiWithLspdfr = True` brings them back.

### Fixed

- **The phone vanishing.**
- **Notifications off the edge on ultrawide screens,** and the avatar covering a notification's title.
- **Q / E in F9 HUD OPTIONS** now switch pages, and do nothing on a single-page menu. The F9 menu's text no longer comes up blank for some players.
- **The pause menu's Settings tabs.**
- **Clothes shops:** you can change clothes again, the GTA menu no longer opens on top of ours, and E now only gets held inside the shop itself, so E works again near shops (saving at a bed and the like). The shooting range works again.
- **Wardrobes** no longer hold the pause menu.
- **A mask shown as a hat** on the ITEMS wheel.
- **Greet and Antagonize** work without aiming.
- **Esc spam:** Esc and P now open and close the pause menu cleanly, and still work after weeks of PC uptime. Several other features had the same uptime bug (rooms on the minimap among them).
- **Store robbery:** the cashier no longer cowers or runs off instead of filling the bag.
- **Michael's outfit crash:** changing outfits from the saved-outfit slot twice no longer crashes the game.
- **Bags** (Franklin's and others) are detected as bags.
- **The pause menu's cards** drawing in the wrong order.
- **FPS drop entering interiors:** the minimap's floor plans now load off the game thread, once.
- **World mode and ped mods:** with `[World]` on, NPCs no longer walk into walls, freeze, or vanish when killed. Peds the HUD lets go of get their orders cleared, and the HUD no longer takes other mods' drivers or slows their peds. `GTA6Hud.ini [World] SafePeds` (False = as before).
- **Character switches leave no permanent peds behind.** The one you leave stays at least 90 s, then goes back to the game once you're far away or it's off screen. `[Swap] ReleaseLeftPeds`.
- **Settings with non-English text** (translations, accented names) no longer get garbled when a setting is saved.

### Known, not fixed

- **The 3D pause map is new and untested in game.** If it misbehaves, turn it off in F9 HUD OPTIONS (or `Map3DLive = False`) and tell us what you saw.
- **Crashes after a few minutes of play:** no cause found yet. Please send `scripts\ViExtras.log` and `ScriptHookVDotNet.log`.
- **The phone's map button opens the old map:** no cause found yet. A log from when it happens helps.
- **An add-on mask not counted as a mask:** send the `[Masks]` line from ViExtras.log, and it can be added to `GTA6Hud.ini [Masks] Extra`.

## 3.0.3 beta test (1 December 2026)

The fourth beta: more of GTA VI's own art from its game files, new GTA VI features, and GTA VI's text sizes. Everything in 3.0.2 and the betas below is in it too. Nothing here has been seen in game yet.

### Added

- **A BAG tab in the weapon wheel, and tabs at the trunk.** While you wear a stash bag, the weapon wheel has a third tab, BAG, after ITEMS (Q / RB), with the bag's page: its loot, two guns, the spare mask and the change of clothes. An open trunk has tabs, switched with Q or LB / RB: WEAPONS (the guns, as before), OUTFITS (5), ACCESSORIES (3 masks, 3 hats, 3 glasses) and BAGS. OUTFITS and ACCESSORIES are your own car's only; any car's trunk takes bags. A gun over the wheel's slot limit now goes to your personal vehicle's trunk when it fits there, and is dropped only when it doesn't. `ViExtras.ini [Inventory] TrunkTabs, SparesToTrunk`. Not seen in game yet.
- **GTA VI's pistol reticle,** as GTA VI's own gameplay recordings show it: three short bars with a dark edge and nothing in the middle. They close in to 5 px from the centre as you steady and open to about 30 px while you move or fire. They turn yellow over someone's body and red over a head, and become a small hollow circle while you reload. The bars and marks are 2.8.2's reticle pieces (the vihud pack's vicepoint), so nothing new has to be installed for them. Other guns keep 3.0.2's reticles, since no recording shows GTA VI's yet. `ViExtras.ini [Switches] GtaViReticles = False` gives the pistol 3.0.2's ticks again.
- **A hit mark on every hit,** as in GTA VI: the four-wedge X over the reticle is yellow when the person lives and red when the hit kills them. It's white when only their armour was hit. Before, it showed only on kills.
- **Fridges.** A store's drink fridge gets the vending machines' BROWSE list (sodas, water, energy drinks, beer, with prices), and a kitchen fridge at home gives the same for free. GTA6Hud's own BUY on the drinks shelf steps aside while the list is up; its other shelves keep theirs. `[Switches] Fridges` (needs `Vending`).
- **Markers over heads,** off by default: the police badge over cops while you're wanted, a yellow triangle over security guards, and a yellow "!" over anyone calling the police. GTA VI draws nothing over heads in any recording, so `[OverheadMarkers] Police`, `Security` and `Callers` are all `False`. Turn them on there if you want them.
- **The threat ring,** built from the clip of GTA VI's guard. Each security guard who sees you gets a yellow marker on a ring round the middle of the screen: a thin tapered arc with a triangle on its outer side pointing at them. So does a cop who sees you with a gun out while you aren't wanted, and anyone fleeing you, fighting you or phoning the police on you. It's drawn like the police lights' arrow, in yellow, 429 px out at 1080p, and glows for 0.7 s as it appears. Several can show at once, and each goes as soon as that person calms down or leaves. GTA VI's blue (police) and red (spotted) markers aren't in any recording yet. `[Switches] ThreatRing`, `[ThreatRing]` (`Security`, `Police`, `Peds`, `Range`).
- **Criminal profile on the pause menu.** The JASON & LUCIA page shows the character's criminal profile (tier and face) under the skills, as GTA VI does. `[Switcher] ProfileRow`.
- **The whole HUD in a 16:9 frame on ultrawide screens,** as GTA VI does it. On a screen wider than 16:9 (21:9, 32:9) the main HUD, ViExtras, the customs menu and the minimap now all sit inside one centred 16:9 frame, so the vehicle card is over the map again and nothing hugs the far edges. Markers over people, doors and pickups stay on them (also out in the side areas), and the vignette, cinema bars and edge glows still fill the whole screen. GTA's safe zone is taken inside the frame. 16:9, 16:10 and 4:3 screens are unchanged. `GTA6Hud.ini [Ultrawide] HudFrame = Auto` (framed when the screen is more than 1 % wider than 16:9), `On` or `Off` (the old layout). It replaces 3.0.3's experimental `ViExtras.ini [Ultrawide] Frame`, which is no longer read. Not seen in game yet (GTA6Hud chain step 29, ViMinimap viminimap_frame).
- **Smaller prompts in the world.** The key, icon and label over things you can use are 35 % smaller, closer to GTA VI. `GTA6Hud.ini [Interact] PromptScale` (0.65; 1 is the old size, 0.5 the smallest). Not seen in game yet (chain step 28).
- **Character switch on a controller, GTA VI's way.** Hold D-pad Left and the cards come up; RB steps to the next character, let go to switch (in a vehicle, where holding D-pad Left is the radio: D-pad Left + RB). The cards sit bottom right, where GTA VI has them. `ViExtras.ini [Switcher] PadButton` (DpadLeft+RB; DpadRight+RB and DpadDown still there). Not seen in game yet.
- **Prompts follow where you aim.** A car's break-in and door prompts, and the prompts on things, now come up when the camera points at the car or the thing, not only at one exact spot; the door is the front door nearest where you look. `GTA6Hud.ini [Interact] AimRay` (true). The gap between the key and its words is GTA VI's at the smaller size. Not seen in game yet (chain steps 32 and 33).
- **Vending and fridge lists, GTA VI's way.** The list fades the same at both ends, rail line included, and a drink you can't afford is greyed with "Not enough cash" under it when picked. Not seen in game yet.

- **The minimap and compass hide when something covers the screen.** They were drawn over the phone's internet browser (and other full-screen views). The minimap, the compass strip and the rest of ViExtras' HUD (the area name, wanted box, prompts, radio card, skill notes, crosshair, nitrous pip) now all follow one check, worked out once a frame: the pause menu, a cutscene, character switch, loading screen, black screen or game warning, a HUD shop, camera or menu, the crash cam or binoculars, the phone's browser or camera, the game hiding its own HUD, and any camera that isn't your view (a TV, security camera, telescope, heist board, cinema, shop, minigame or mission camera). The minimap no longer waits a fifth of a second to hide for a cutscene, switch or black screen. The HUD's own bars, top-right cluster, vehicle card, location plate, notices, objective and police arrows now also hide over the phone's browser or camera, a game warning and the loading screen. Not seen in game yet (ViMinimap patch viminimap_cover, ViExtras, GTA6Hud patch).
- **3.0's words in your language.** The lines 3.0 added are in the language files: the stash bag and its page, picking things up, the vending and fridge lists with their drinks and snacks, the radio menu's vehicle controls (headlights, doors, windows, seats), heat cleared, the character switch messages, and the new pause menu (QUIT GAME, the settings' descriptions, skills, criminal profile, map destination). Spanish, French, German, Italian and Brazilian Portuguese have them all; Polish, Russian, Korean, Japanese and Chinese show these new lines in English until they're translated. The stash bag's page now draws through the HUD's text like the rest, so it's translated and falls back to the game's own letters for Polish or Russian. `tools\lang\lang_sync.py` keeps the eleven files in step (ViExtras, ViSwitch).
- **The HUD's tips in your language too.** A tip (the box under the minimap) is now translated as a whole and then broken into lines, so a translated tip is found and shown in your language (it used to be split first, in English, and no line matched). The fence and gym blips' names, the "pause menu's art isn't loaded" notice and the store staff's refusal are translated as well, and the help pages read `scripts\Hud\Lang\<code>\help.txt` when your language has one (English otherwise) (GTA6Hud).
- **Rooms on the minimap.** Inside a shop, a bank, a safehouse or another of 56 of the game's interiors, the minimap shows that floor in 3D in GTA VI's style: a grey floor, light walls and the low shelves and counters, turning with the map, while the streets outside go dark. The map zooms in close, a few metres around you (MiniMap.settings InteriorZoom, in percent, default 200), and puts you in the middle, and eases back out when you leave. Only the room you're in is loaded. Not seen in game yet.
### Changed

- **The mission objective sits where GTA VI's does,** a little lower at the bottom centre (16 px at 1080p), as GTA VI's own footage shows it. Not seen in game yet (chain step 50).
- **GTA VI's HUD peek.** Hold Z or d-pad down to bring up the whole HUD for a moment: the bars and the money stay up for a couple of seconds after you let go, and in a vehicle the vehicle's info card opens above the vehicle card (R3 or C for its second page). Not seen in game yet (chain step 49).
- **The character page, GTA VI's way.** The pause menu's first tab now shows two panels, as GTA VI's JASON & LUCIA page does: you on the left and your partner (the last character you switched from) on the right, each with a portrait, the criminal profile, cash, skills and record, and a chip at the bottom with the pair and your balances. Not seen in game yet (chain step 48).
- **The vehicle card has a second page.** At the shop, the car lot and the race meet rentals, the vehicle's stats card shows two page dots and R3 (C on a keyboard) above it, as in GTA VI; R3 turns to a page with the vehicle's type, its seats and its body condition, with the rating under them. Not seen in game yet (chain step 47).
- **PROGRESS counts its cards.** Under the row of challenge categories the pause menu's PROGRESS page shows which one you're on of how many ("3 /  8"), as GTA VI's carousel does. Not seen in game yet (chain step 46).
- **The BRIEF page, GTA VI's way.** The pause menu's BRIEF page now lists what was said, the help you got and the mission objectives this session, newest first, each with who said it in their own colour (you, Cops, a Local). The list on the left filters it: All, Dialogue, Help Text, Objective Text (Left / Right or a click). Not seen in game yet (chain step 45).
- **The weapon wheel, GTA VI's way.** The name in the middle is in GTA VI's teal with the gun's class under it (SIDEARM, LONGARM, MELEE, THROWABLE, EQUIPMENT, or IN HAND), and a stats card at the bottom right shows DAMAGE, ACCURACY, HANDLING and RANGE out of 10, with the ammo on a second page (R3 or C). `GTA6Hud.ini [GunInfo] StatsCard`. The help box now puts the words the game marks as important in bold. Not seen in game yet (chain step 44).
- **Short notes on the right, as in GTA VI.** Short messages such as "Not enough cash" and "Health is full" now show as a white line on the right, under the money, with a small icon (wallet, health, bag), instead of in GTA's feed. The list is `scripts\Hud\Data\sidenotes.txt`; `GTA6Hud.ini [Notifications] SideNotes = False` sends them all to the feed again. The help box at the top left now fits its text instead of always being full width, with GTA VI's line spacing and the key to press in bold. Not seen in game yet (chain step 43).
- **Closer to GTA VI's own HUD.** The money figures are smaller (as GTA VI sizes them), with a smaller disc and closer rows, and a new amount counts up to its value instead of jumping. The vehicle card's make logo is larger and much fainter behind the name, the make is the dim line and the model the bright one. The weapon wheel names a weapon, throwable or piece of equipment in teal, and its diagonal and bottom slots sit where GTA VI's do. The gaps in the prompts over things are GTA VI's (the prompts don't get bigger). Not seen in game yet (chain step 41).
- **Break-in only at the front doors, from any reasonable angle.** The car door prompt and the break-in choices (slim jim, key cloner, smash) came up only when the camera pointed almost straight at a door, and could pick a back door. Now they target the nearer front door and come up when you look roughly towards it (`[Interact] DoorCone`, 70 degrees). `GTA6Hud.doors.log` notes which door was picked and why. Not seen in game yet (chain step 28).
- **The wanted box steps down under a long help box** instead of being covered by it (a long tip, or a translated one), and GTA's feed follows it. The nitrous tip no longer sits on the status bars: it goes under them and waits while a help box is up.
- **The fence is somewhere you can find.** Selling a stolen car or the bag of stolen goods worked at any garage, car wash or repair icon, so nobody knew where the fence was, and a car wash isn't where GTA VI sells a car. Now, as in GTA VI, cars sell at five scrap and auto yards spread over the map (La Mesa, El Burro Heights, Rancho, the Grand Senora desert, Paleto Bay) and the bag goes to five fences (a Little Seoul shop strip, Mirror Park, the Puerto Del Sol marina, Sandy Shores, Paleto Bay), each marked with a green icon and its name on the minimap (on the pause map, a green dot with the name). They're all in one file you can edit, `scripts\Hud\World\places.txt` (`GTA6Hud.ini [Places] File`). `[Fence] GameBlips = True` lets the garages, car washes and repair shops buy as well, as before. The gym at Muscle Sands gets a minimap icon too (`ViExtras.ini [Gym] MapIcons`). Not seen in game yet (GTA6Hud patch, chain step 27).
- **Character switch cards as GTA VI shows them:** two 90 px portraits side by side with no gap, the switch button (RB, or E on a keyboard) on their left, and the strip centred top to bottom. Each card has its criminal profile face on its bottom edge and no name. The pair is who you play and who you've picked: LB / RB (Q / E) still step through all five characters, and Jason and Lucia side by side get the heart on their seam. The picked card has a thin white frame on a grey backdrop. On a controller the help no longer lists D-pad Left for picking: most pads don't report it while D-pad Right is held.
- **Slim jim as in GTA VI:** on the hidden spot the stick turns pink and the bottom half fills from its right end in about a third of a second. Off the spot, whatever was filled drains away, and working the stick only raises a short white sliver that falls back. Full, it flashes white and goes back to pink before the door opens.
- **Hotwiring as in GTA VI:** with both sticks on their spots, the two halves fill from their bottom ends in about half a second (`[Hotwire] Seconds = 0.45`). One stick on its own fills nothing, and losing either spot drains it at once. Full, it flashes white with a glow. The rings' centres are 120 px apart.
- **The key cloner is GTA VI's ring:** a full ring round the R stick, filling clockwise from 12 o'clock. Turn the stick round it to find the spot. Off the spot it fills white and slowly, and drops back to empty when the spot moves on. On the spot the stick turns pink and it fills fast. The old three-press timing game, and its alarm after three misses, are gone.
- **The honor pop is off by default.** GTA VI shows no deed popup in any recording; the corner panel stays. `ViExtras.ini [Honor] CentrePop = True` brings the pop back.
- **More of GTA VI's own pictures:** the controller glyphs in prompts and menus (the d-pad, sticks and Xbox buttons), the hold-to-interact ring (GTA VI's own ring, frame by frame) and the pause map's INDEX icons (GTA VI's map filter icons). The full list is in `GTA VI-HUD\3.0.2 art map.md` (3.0.3 additions).
- **GTA VI's text sizes,** decoded from its style sheet: the vehicle name and the prompt labels are 26 px, as GTA VI's are. The rest of the HUD's text already had GTA VI's sizes.
- **The weapon wheel's tiles are GTA VI's size** (190 x 122) and its faint ring is a 563 px circle.
- **The new-game loading screen shows the VI logo** in the corner instead of GTA V's.

### Fixed (after the recordings check)

- **The status bars make way for GTA's tips.** While a help box is showing at the top left, the health and other bars there step aside, so they no longer cover its first line (GTA6Hud patch).

### Fixed (after beta test 3's reports)

None of this has been seen in game yet.

- **Controller: the character switch.** The D-pad Right + RB chord now also reads the pad's buttons straight from XInput, because the game's "using keyboard and mouse" flag flips to keyboard with any mouse movement and used to turn the whole chord off. `ViSwitch.log` now says what the pad did (`pad: D-pad Right down ...`, and why it didn't arm), so a report that it won't open says why. With `[Switcher] PadButton = DpadDown` the cards open after a short hold, so a tap on the d-pad is still the d-pad's.
- **Leonida Customs keeps your build.** A car's paint (a pearlescent respray too), wheels and every other part were only on the car itself, and the game makes a car again as stock after loading a save, or once it has streamed out. The whole build is now kept by number plate (`scripts\ViExtras\Save\customs_look.txt`, written when you buy a part) and put back on any car with that plate near you that has lost it. Builds fitted before this version are kept from the next part you buy. `ViCustoms.ini [Customs] KeepBuilds = False` turns it off.
- **Jason and Lucia after dying, being busted or surrendering.** The game's own respawn put you back as a story character. Who you were when you went down is noted, and once the respawn is over you're Jason or Lucia again (with your weapons, health and outfit). `ViSwitch.log` has "went down as ..." and "respawn: ..." lines.
- **Pictures missing after Alt-Tab, the fuel icon with them.** The HUD's picture dictionaries were asked for once and never again, so when the game dropped them with the window in the background they stayed gone. They're checked about once a second now, and asked for again (GTA6Hud patch and ViExtras). The fuel icon is a file picture rather than one of these dictionaries, so it may not be the same cause: say if it still goes.
- **Focus mode's yellow screen (also in the settings page).** The cause isn't proven. The one candidate left is the game's looping FocusIn screen effect staying on once the HUD's own overlay is gone (the overlay isn't drawn while the game is paused, the effect isn't paused with it). The effect is now stopped whenever the game is paused or Focus isn't asking for it, and asked for again when it isn't running while Focus is on (ViExtras; `ViExtras.log` says "stopped a FocusIn screen effect ..." once if it ever had to). `ViExtras.ini [Focus] ScreenEffect = False` still leaves the effect out altogether.
- **The pause menu's GAME list** no longer has Load Game, New Game and Replay Mission: they closed the VI menu and opened the game's own. Quick Save, Save Game and Quit Game stay (GTA6Hud patch, chain step 24).
- **A carried body.** Not changed: the cause of the stiff or upside-down body isn't known. The video sent for it shows a busted and respawn sequence, not a carry. GTA6Hud writes `GTA6Hud.carry.log` (the body's state when a carry starts, and when it hangs upside down or is a ragdoll) so the next report can say what it was. Trunk, pickup bed and seat placement are untouched.
- **Race GPS route (Del Perro Coastal).** Not changed: the route drawn on the minimap in the video follows the road, and the route and checkpoint data for the race agree, so no fault was found. If the line points wrong at a spot, say which checkpoint.

### Changed (beta test 5)
- **The pause map is sharp when you zoom in, and looks like a 3D map.** New high-detail tiles at 4 px per map unit (the old ones were 1 and 2) replace the detail tiles, day and night: muted green land with soft shading, teal water, pale beaches, pale roads with a fine edge, pale yellow highways, thin rails and paths, and grey-blue buildings with a baked 3D look (roofs raised, the south walls darker). The land, water and shading come from the old tiles, smoothed; roads, rails and buildings are redrawn from the minimap's map data, so the night map no longer has the old blocky beaches. Blips, the waypoint, the heat area and the INDEX are drawn exactly as before, on the same spots. `GTA6Hud.ini [PauseMap] Map3D = False` brings the old tiles back; they also show while the new ones load. Needs the updated vihudfonts pack (in the package); costs about 22 MB of video memory per set while the map is open, handed back when the menu closes. The data only has the minimap's 3,589 buildings, so outer districts have fewer. No coastline or rivers in that data: those keep the tile art's own look, smoothed. Not seen in game yet (GTA6Hud patch, chain step 25).

### Changed (beta test 6)
- **The Slim Jim and Poo Bag weapons are a pack of their own, `vihudweapons`.** Two players' games crashed (a black screen, or Story Mode's loading screen, before any script ran) after 2.8.2. One got past it by taking the six weapon files out of `vihudanims`' startup list. Whether the weapons are the cause isn't proven, and it likely needs a particular mix of other add-on weapon mods. So they moved: their six weapon files (`weaponslimjim`, `weaponanimations_slimjim`, `weaponarchetypes_slimjim`, and the three for the poo bag), their models (`w_me_slimjim`, `w_ex_poobag`, `w_ex_poobag_hi`), the poo bag's particle asset and their two names are in `vihudweapons` now (Legacy and Enhanced, registered last in `dlclist.xml`). `vihudanims` keeps the animations and the props. The package installs all four packs, and a crash while loading is cured by deleting the `vihudweapons` line from `dlclist.xml` (or its folder): the HUD, the animations and the props keep working. The install guides' "Something went wrong?" tables say how.
- **The weapon files are as plain as before, and no new risk was found in them.** Compared with the game's own DLC weapon files: same layout as Rockstar's melee and thrown weapons (own slot, a navigate and best-weapon order that no game weapon uses, `WHEEL_UNARMED_MELEE` / `WHEEL_THROWABLE_SPECIAL`, empty `CamoDiffuseTexIdxs`, nothing in them that the game's own files don't have). Nothing was changed in them except where they are. The pack's order in `setup2.xml` is 103 (`vihudanims` stays 102).
- **ViExtras without `vihudweapons`:** the Slim Jim and Poo Bag weapons are off, with one line in `ViExtras.log` each ("the Slim Jim weapon is off ...", "the Poo Bag weapon is off ..."), no repeats, no error. The slim jim at doors, its animations and the dogs and their bags still work (a bag is thrown as a snowball without the weapon). GTA6Hud doesn't use the weapons.
- **The pause map's yellow roads are freeways only.** Before, the tile art's brightness picked them, so ordinary downtown streets and the port's container-yard roads were yellow. Now a road is yellow if it is a freeway (wide all along, both carriageways together) or a ramp that runs on from one. Avenues, side streets and yard roads are pale grey. A freeway built as a single narrow carriageway is grey too.
- **The night sea no longer has blocky depth bands.** The water's colours are smoothed over a wider area (the shallows still lighten toward the beach), day and night.

### Fixed (players' reports)

- **One prompt at a store fridge: BROWSE.** GTA6Hud's BUY COLA and the fridge's BROWSE took turns as you walked along the doors, and with the BROWSE list open, E could buy a cola instead. GTA6Hud's BUY now stands down anywhere along a fridge row (every door, from any side, list open or not), and BROWSE comes up wherever BUY would have; the other shelves keep their BUY (ViExtras, from a player's recording).
Not seen in game yet.

- **The mouse wheel switches an aircraft's weapons again.** In the Buzzard, jets and other armed vehicles, scrolling didn't swap missiles and cannon: the HUD's weapon wheel took the vehicle weapon scroll every frame, even while closed. In a vehicle whose weapons the game lets you switch (aircraft, armed cars and boats), the scroll is now the game's while the wheel is closed. `GTA6Hud.ini [Wheel] Scroll = False` keeps the HUD off the scroll altogether (the open wheel then picks with the arrows, D-pad and mouse buttons only). `GTA6Hud.wheel.log` has a line for each vehicle you get into (GTA6Hud patch, chain step 26).
- **The MASKS tile puts back the mask you took off.** It used to know only each character's story mask, so another mask, or the story mask in another colour, came back as the red one. Now it remembers, for each character, the exact mask it took off (which one and its colour) and puts that back, also after a reload. A character who never wore one still gets the story mask (GTA6Hud patch, chain step 26).
- **Every mask counts as a mask.** The police, witnesses and store clerks now use one check, in GTA6Hud and ViExtras alike. It counts the story masks in every colour (the green lucha mask too), Michael, Franklin and Trevor's mask props (hockey, orc, pig, skull, ape, monkey, calavera, which counted only with glasses on), and the online characters' masks. A story character's beard never counts. Add-on masks can be listed in `GTA6Hud.ini [Masks] Extra`. `ViExtras.log` has a `[Masks]` line whenever the player's mask goes on or off, saying what is worn and why it counts or not.
- **No more thin lines across the zoomed-in pause map.** A one-pixel line in sea colour showed at the edges of the map's high-detail tiles when you zoomed in. Each tile was sampled with its opposite edge (the sea) blended in. The tiles now overlap their neighbours slightly and are drawn cropped to their own area, so the edges join cleanly (needs the updated vihudfonts pack; GTA6Hud patch, chain step 30).
- **The pause map stays sharp at full zoom in the city.** From map zoom 5.5 the city is drawn from finer pieces, about 16 px per map unit (4x the tiles), in the same style, day and night: Downtown, Vinewood, the port and the city around them (49 squares of 64 x 64 units). Only the pieces on screen are loaded, at most 32 at a time (about 22 MB of video memory), nearest the middle first. Pieces off screen for a second, all of them when you zoom out, and everything when the menu closes are handed back (if you switch to another pause page without closing, the pieces stay until the menu closes). The tiles show underneath while a piece loads. `GTA6Hud.ini [PauseMap] ZoomDetail = False` turns it off. `GTA6Hud.mapzoom.log` has a line each time the map closes (most pieces held, loads, failures). Outside those 49 squares the map stays at the tiles' sharpness. Needs the updated vihudfonts pack (about 69 MB more on disk); not seen in game yet (chain step 30).

### Known, not fixed
- **A blip's tick on the pause map** can't be read from the game, so a ticked blip isn't marked.

## 3.0.2 beta test (1 December 2026)

The third beta: GTA VI's own art and fonts from its game files, and the fixes for what the 3.0 beta testers found. Everything in 3.0.1 and the 3.0 beta test below is in it too.

### Changed

- **GTA VI's own pictures.** Where GTA VI's files have the same picture, the HUD now draws GTA VI's shape in place of its own drawing, keeping the HUD's colours and sizes: the status-bar icons, the wanted stars in every state, the six recognition icons, the money icons, the vehicle gauge icons, the pause menu's icons and its VI mark, Jason's and Lucia's switch portraits, the minimap's player arrow and waypoint, 33 everyday map blips (stores, garage, safehouse, police, hospital, gun shop, clothes, barber, tattoo, bar, gas, taxi, bus, train, dock and more) and the controller button pictures. The full list is in `GTA VI-HUD\3.0.2 art map.md`.
- **GTA VI's own fonts.** The HUD's text now uses GTA VI's GTA Art Deco (regular and bold) from its game files, at the same sizes: everything ViExtras writes, GTA6Hud's text (its sprite font atlases) and the switch names.
- **The binoculars picture is 2.8.2's again** (GTA VI's files have none; 3.0's redraw is gone).
- **The criminal profile can show GTA VI's own icons:** `ViExtras.ini` `[Switcher] ProfileFaces = GtaVi` (still icons, with the change flash). The default stays `Animated`; `Off` shows the honor faces.
- **The version says 3.0.2.**

### Fixed

- **A dropped gun is no longer picked up as a hat.** When a ped's hat or helmet came off, the HUD took the nearest new object by their head as the dropped hat, which was often their gun; PICK UP HAT then put the gun on your head. Only hat-sized objects that aren't weapons count now (GTA6Hud patch).
- **The engine, oil and nitro rings stay up while they matter:** while the nitro boosts (and 2 s after), while its tank is low or refilling, and for 4 s after the engine takes a hit, as well as when the engine or tank is low (ViExtras).
- **Other mods' blips show on the pause map.** It only showed blips of the sprites it has pictures for; now every blip the game shows on its own big map is there, those without a picture as a dot in their own colour (GTA6Hud patch).
- **Handing over the bag can't crash the game through the bag's look on your character:** the bag only comes off when its clothing variation is valid for that character (GTA6Hud patch). If the game still closes when you stash the bag, please send the logs.
- **The heat area shows on the pause map,** as GTA VI does: after the police lose you, the area they still search is red on the pause map as on the minimap (GTA6Hud patch).

## 3.0.1 beta test (29 November 2026)

The second beta, posted on the Discord after the 3.0 beta test (`3.0.1_beta_test_Legacy.oiv` / `3.0.1_beta_test_Enhanced.oiv`). Everything in the 3.0 beta test below is in it too.

### Added

- **Criminal profile faces on the character cards,** as GTA VI shows them (hold Left Alt). Each character's honor picks their tier's face: Professional, Hardened, Violent, Psycho, or Irredeemable once honor has broken, and an angel at the very top (`[Switcher] AngelFaceAt`, 800). A face plays its animation the first time the cards open. When a character's tier has changed since you last saw the cards, the new face plays its change animation a second after they open, while the card's border flashes in its colour (in over 0.5 s, out over 1 s, on GTA VI's curves). The faces are the user's own drawings and ship in the vihudfonts pack (`vix_temperament`, `tools/render/temperament_art.py`). `ViExtras.ini` `[Switcher] ProfileFaces = False` brings back the honor faces; `FaceAnimation` as before.

### Changed

- **Switch character on a controller as in GTA VI: hold D-pad Right, then press RB.** The cards stay up while D-pad Right is held; LB / RB (or D-pad Left) pick, and letting go of D-pad Right switches. It works in a vehicle too. While the chord is held, RB doesn't take cover or pull the handbrake, and D-pad Right doesn't switch the headlights or open the HUD's vehicle weapon wheel (that wheel waits a third of a second for an RB, then opens as before). D-pad Right is still the game's context button on foot, so a prompt within reach takes the press. Left Alt on the keyboard is unchanged. `ViExtras.ini` `[Switcher] PadButton = DpadDown` brings back GTA V's hold D-pad Down (ViSwitch).
- **Quit Game in the pause menu.** System > GAME ends with QUIT GAME, under Replay Mission ("Quit to the desktop. Unsaved progress will be lost."). It asks first, in the menu's own look: QUIT GAME? with Quit and Cancel; Cross / A or Enter confirms, Circle / B, Esc or Backspace cancels. Quitting is the game's own quit to the desktop (GTA6Hud patch).
- **The version says 3.0.1.** The package names, the installer's name and version, and the version in `scripts\ViExtras.log`'s first line (ViExtras and ViCustoms).

### Fixed

- **The notification movie is back (it was missing from the 3.0 beta).** The 3.0 beta packages left out the HUD's notification movie (`game_stream.gfx` in `update.rpf`'s `scaleform_frontend.rpf`), which every package since 2.7.2 (Legacy) and 2.8.0 (Enhanced) installs. Without it, Legacy's notifications sat under the 3D minimap again and Enhanced's came out a washed-out grey. 3.0.1 installs it as 2.8.2 did, the same file. The package build now refuses to make a HUD package without it.
- **The character cards always show a face.** With the criminal profile faces' list in the game but not their pictures (a game that had the faces installed by hand, updated with the 3.0 beta, whose packs didn't have them), every card's face was blank. Now the cards show the faces only once their pictures are loaded, and the honor faces otherwise (`scripts\ViExtras.log` says so).

## 3.0 beta test (29 November 2026)

The first 3.0 beta, posted on the Discord for testers (`3.0_beta_test_Legacy.oiv` / `3.0_beta_test_Enhanced.oiv`). Not on the Releases page yet.

### Changed

- **The radio wheel is GTA VI's radio menu now, with a VEHICLE tab.** Measured against the game: VEHICLE / RADIO / ON DEMAND down the left (Up / Down, or the right stick), five tiles on a dark slate under a fixed white frame with L1, a scrollbar and R1 under them, the station, song and artist in white capitals, and TURN OFF / TURN ON on the right in place of the RADIO OFF tile and the mute icon: while the radio is off the tiles dim and you can browse, and TURN ON plays the station in the frame (the mute key still turns it off and on anywhere). LB / RB step on a controller. VEHICLE has the car's controls: the headlights (automatic, off, low beam, high beam), hazards, underglow, engine, trunk, hood, doors, windows, seat, both indicators and the interior light, and Square (X) on DOORS, WINDOWS or SEAT lists each one; a passenger gets their own door and window and SEAT. On Demand works as before. `ViExtras.ini` `[Radio] Gta6Look = False` brings back the old wheel, `VehicleTab = False` leaves the car's controls out (ViExtras; the VEHICLE icons are `vix_vehctl` in the vihudfonts pack).
- **Skills live on the pause menu, as in GTA VI.** K now opens the pause menu on your character's tab, which is named after whoever you're playing (MICHAEL, FRANKLIN, TREVOR, LUCIA or JASON) and lists their skills, Health included. Jason gets skills of his own, as Lucia has. `ViExtras.ini` `[Skills] OldPanel = True` brings back the old skills panel (GTA6Hud patch and ViExtras).
- **Notifications stay out of the way of the character cards,** as GTA VI shows nothing else while you pick: GTA's own F1 / F2 Rockstar Editor hints, which popped up mid-screen on Left Alt, now wait until the cards close (`[Switcher] HideFeed`).
- **The wanted stars work like GTA VI's.** Measured against a robbery and chase in the game itself: the star is white while the cops can see you and know who you are, hollow while they can see you but have never seen your face (wear a mask), grey while they're on their way or have lost sight of you, and it flashes once you slip out of their search. After you've lost them, the chase's stars stay in dark red for the heat (hollow if they never saw your face) with what they have on you under it, until you've gone a way off or a couple of minutes have passed; nobody comes after you for it. `ViExtras.ini` `[WantedStars]` (`Gta6Looks = False` keeps the old looks).
- **What the police have on you shows without stars too,** as in GTA VI: the outfit, face or car icons stay under the corner through the heat after a chase, and go out as you change (GTA6Hud patch and ViExtras).
- **The minimap's colours follow GTA VI's wanted states:** blue while the police are told and on their way, red while they can see you or you're shooting, pale grey once they've lost sight of you, and after you've lost them the heat area round where they last saw you is washed pale pink, with the map outside it darker (ViMinimap patch; `ChaseFlash = 0` in `MiniMap.settings` keeps the old tint).
- **A third money row for the bag,** as in GTA VI: under BuckMe and your cash, what you're carrying to stash or sell (the robbery bag and stolen goods), with a bag icon and a teal ring that fills as the bag does. It only shows while there's something in it, and the money comes up when something goes in (GTA6Hud patch).
- **GTA VI's compass strip across the top of the screen:** the way you're facing, N / E / S / W, the map's icons where they lie and your waypoint with how far it is. It turns blue while the police are on their way, red once they've seen you with a black gap pointing the way out of their search (wider as you get away), and dark red through the heat after you've lost them (`ViExtras.ini` `[Switches] CompassStrip`, settings in `[CompassStrip]`).
- **GTA VI's money, pickup notes and loot prompts:** the money rows show only what matters (the bag's row while there's anything in it, the wallet and BuckMe when they change, all of them on a peek; `GTA6Hud.ini` `[TopRight] MoneyRowsAlways`); cash you gain or spend and what goes into the bag show as notes on the right with their icon, "+ $448" with the wallet, "+ $3,600" with the bag (`[CashPopups] AsNotes`); and prompts to take money or drugs show the item's icon and name, as GTA VI's do: CASH, STASH, the drug's name, LOOT (`[Prompts] LootIcons`). GTA6Hud patch.
- **More of GTA VI's wanted look, from new footage of the game:** once the police lose sight of you the stars turn hollow with a grey outline, the flash once you're out of their search slows to GTA VI's 2-second cycle (`ViExtras.ini` `[WantedStars] FlashMs`), and the icons for what they have on you are GTA VI's darker red with a thin dark rim (GTA6Hud patch and ViExtras).
- **BUSTED and WASTED like GTA VI's:** BUSTED is a white word over a blue black-and-white picture, from a low camera a few metres off; WASTED opens on a slow black-and-white shot of the fall before the red and the word come in (`ViWasted.ini` `[Busted] Colour`, `Wash`, `BlackWhite`; `[Wasted] BlackWhiteMs`).
- **Vending machines like GTA VI's:** at a coffee, soda, water, snack or cigarette machine the prompt says BROWSE, and E opens its list beside it: each row shows what it does with the status bars' icons (stamina, focus, health) and its price, COFFEE ($2), SPRUNK SODA ($2), METEORITE BAR ($1) and the rest. While it's open the status bars and money come up, and the bars preview the picked item (stamina and focus show their buffed look, health how much it heals; GTA6Hud patch). Buying pays from your cash and you drink or eat it on the spot, then the right side says "Stamina buffed", "Focus buffed" or "Health buffed" with its icon. A gumball machine is one prompt, BUY GUMBALL ($1) (`ViExtras.ini` `[Switches] Vending`).
- **The pause map goes dark at night,** like GTA VI's dark map: the grass stays a deep green, beaches turn brown, the sea indigo, built-up ground navy and the streets a pale lavender, fading through dusk and dawn with the minimap (`MiniMap.settings` `DayNight`, `DayStartsAt`, `NightStartsAt`, `DuskDawn`; GTA6Hud's MAP DAY/NIGHT setting turns both off). GTA6Hud patch; the night map is `vix_mapnight` in the vihudfonts pack.
- **You always have the key cloner too,** as in GTA VI: nothing to buy at the counter and no five cars to sell to a fence first, for every character, older saves included. Cars with an electronic lock still need it, and you have it. The tips telling you to buy a key cloner or a slim jim are gone (`GTA6Hud.ini` `[KeyCloner] AlwaysOwned = False` brings back buying it; GTA6Hud patch).
- **You always have a slim jim,** as in GTA VI: SLIM JIM is there at every locked car door from the start, with nothing to buy first (`ViExtras.ini` `[SlimJim] AlwaysHave = False` brings back buying it).
- **"Appearance heat cleared"** and the like, as in GTA VI: while the police are after you or in the heat, masking up, changing clothes or getting another car puts a note on the right with that icon after it (`ViExtras.ini` `[WantedStars] ClearedNotes`).
- **The money sits under your gun,** as in GTA VI: top to bottom the stars, what the police have on you, the ammo, the gun, then BuckMe and the wallet (GTA6Hud patch).
- **The status bars are GTA VI's size and colours.** Measured against the game itself now that it's out: the bars are thinner and sit a little higher and wider apart, health and stamina are the same length with focus shorter, the mark on the health bar is where the game has it, and the three fills are the game's pink, mint and purple. `GTA6Hud.ini` `[TopLeft]` and `[Colors]`.
- **The status bars behave like GTA VI's:** each keeps its own length when another one hides, Lucia's are full length too (`GTA6Hud.ini` `[TopLeft] LuciaHalfBars = True` keeps them half length), and a boosted bar (an energy drink or coffee for stamina, the focus drinks) runs longer, with a notch where it normally ends and a thin ring in its colour round the edge of its icon (GTA6Hud patch).
- **The pause map's cursor snaps to blips,** as GTA's does. On a controller the reticle pulls onto the blip or waypoint under it when you let go of the stick and slows a little as it passes over one; with the mouse the blip under the pointer gets a ring. A card beside it gives its name and how far away it is, and setting a destination there puts the waypoint on the blip itself. The waypoint now comes off from anywhere on its pin, not only right on its point (`GTA6Hud.ini` `[PauseMenu] SnapToBlips`; GTA6Hud patch, thanks to **veltrixion_** for the idea).
- **The fence pays a fence's price, and registering costs half of it.** It paid a car's whole value, $20,000 and more for most cars. Now it pays 12% of it, at most $12,000: about $2,000 for an ordinary car and about $10,000 for a sports car, less for a wreck as before. Registering a car costs about half of what the fence would pay for it, as GTA VI's fence card shows (it cost 35% of the car's value, several times the fence's price). `GTA6Hud.ini` `[Fence] PayoutCut`, `PayoutMax` and `RegisterShare` (GTA6Hud patch).
- **The pause menu looks like GTA VI's.** Esc opens the System menu over the blurred game: the mark (a V, as this is GTA V), then Map, Game, Online, Help, Rockstar Editor and Settings, each with its icon, the picked row on a white bar. P opens the map with GTA VI's tabs along the top, switched with Q / E: your character, Map, Brief and Progress (challenges and collectables). New Help pages explain the mod's features, Settings has GTA VI's rows, toggles and descriptions, and on the map the legend is GTA VI's index on the left (Tab). GTA6Hud patch; the icons are `vix_pausevi` in the vihudfonts pack.
- **The health and focus bars only come up when they matter,** as in GTA VI: when you're hit, healing or low on health, while you use focus, with the weapon wheel and while you hold Z (d-pad down), instead of staying up whenever they aren't full (`GTA6Hud.ini` `[TopLeft] BarsWhenNotFull = True` keeps them up; GTA6Hud patch).
- **The slim jim plays like GTA VI's:** one half meter at the bottom. Push the right stick (or move the mouse) round it to find the hidden spot, which fills it fast; it no longer sets off the alarm (`GTA6Hud.ini` `[BreakIn] SlimJimSpotDegrees`, `SlimJimSeconds`, `SlimJimAlarm`; GTA6Hud patch).
- **Hotwiring like GTA VI:** in a car you broke into, two half meters face each other. Hold both sticks (W / S and the mouse) on their spots, which sit opposite each other like two wire ends, to start the engine (`ViExtras.ini` `[Switches] Hotwire`, settings in `[Hotwire]`).
- **Safes crack like GTA VI's:** a ring on the safe's dial. Turn the right stick (A / D or the mouse) to find the hidden spot and hold it there while the ring fills pink, instead of trying numbers. The meters (slim jim, hotwire, safe) all have GTA VI's mauve track (`GTA6Hud.ini` `[BreakIn] SafeJam`; GTA6Hud patch and ViExtras).
- **Switch the compass strip on and off in game:** HUD OPTIONS (hold V) has a COMPASS row (GTA6Hud patch).
- **The vehicle icons come and go as in GTA VI:** the engine and fuel rings show with the vehicle card when you get in, while you hold Z (d-pad down), and when the engine or tank runs low, instead of the whole time you drive. They're GTA VI's size too, 34 px rings with a 30 px gauge (`GTA6Hud.ini` `[VehicleCard] IconsAlways = True` keeps them up; GTA6Hud patch).
- **The wanted stars are GTA VI's size and move like its:** 26 px, measured on the game, where they were 28, on the same spots. When they come up they slide in from the right into their slots, and a new star shakes as it lights (`GTA6Hud.ini` `[TopRight] ViStarSize`, `StarMotion = False` for no motion; GTA6Hud patch). There are still six slots, as in GTA VI.
- **What the police have on you is in GTA VI's order:** camera, partner, outfit, face, weapon, car. And as in GTA VI, the camera icon shows dimmed while you're inside a building with a weapon out, before the cameras have caught anything; it lights up red once they have (`ViExtras.ini` `[WantedBox] CameraIdle = False` for no dim camera).
- **District titles, as in GTA VI:** coming into another part of the map puts its name across the top, under the compass, in big pale pink spaced capitals for a few seconds (`ViExtras.ini` `[DistrictTitle]`).
- **Progress notes, as in GTA VI:** when a skill goes up, a note bottom right says by how much, "Stamina +1%", with the skill's ring gauge (`ViExtras.ini` `[Skills] ProgressNotes`).
- **The notes on the right slide in,** 20 px from the right as they fade in, as GTA VI's do (GTA6Hud patch).
- **The minimap is GTA VI's size,** 302 x 168.5 at 1080p where it was 312 x 172.5, in the same corner, and the vehicle card, the street name and the turn card above it are the same width, as GTA VI's one column is (`MiniMap.settings` `Gta6Size=0` brings back the old size; ViMinimap and GTA6Hud patch).
- **A police helicopter's light at the edge of the screen,** toward the helicopter, only while you're wanted (as the siren lights; not wanted, no glow, however near it is): its red glow and white heart, drawn from GTA VI's helicopter light, flashing on the siren lights' own pattern and timing. Our own drawing from GTA VI's colours; the siren lights are unchanged (`ViExtras.ini` `[HeliLights] Enabled = False` turns it off).
- **GTA VI's own timings,** read from its game files: the compass, the street and area card, the district title and the notes fade in and out in 0.2 s, the district title waits 0.2 s before it comes in, and a criminal-profile face's change flash comes in over half a second and goes over a second.
- **The new pictures show on Enhanced too:** the pause menu icons, the meters, the compass marker, the progress notes, the vehicle menu icons, the helicopter light, the night map, the binoculars, the garage and dollar icons and the F1-F12 / numpad / mouse key pictures are all in the HUD's packs now.
- **The garage and dollar bill icons on the minimap are sharp,** drawn again at a size that holds up.
- **The vehicle card sits bottom-right while the radio menu is open,** as in GTA VI, where it was left bottom-left in the minimap's place (`ViExtras.ini` `[Radio] CardRight = False` keeps it left; GTA6Hud patch and ViExtras).
- **GTA's own walking and running.** GTA6Hud's heavy on-foot movement (as in RDR2) turned you and changed your speed gradually, on top of GTA's own turning, so a change of direction came late and it was easy to run into people. It's off now; `GTA6Hud.ini` `[RdrMovement] Enabled = True`, near the top, brings it back.

### Fixed

- **Esc in a menu no longer pauses the game too.** At Leonida Customs, a vending machine's list, the radio menu or the old skills panel, Esc or Backspace closed the menu and opened the pause menu at the same time. Now it only closes the menu (GTA6Hud patch, ViExtras and ViCustoms).
- **GTA's own tips sit below the status bars.** The game's help box in the top left (the tutorial tips, and prompts the HUD doesn't redraw) showed behind the health and stamina bars. It's moved down, level with the HUD's own help box (GitHub #14).
- **The fuel nozzle and the dive shop show the right controller button.** Their prompts showed Square, which is jump on foot, while they take Cross (A on Xbox). They show Cross now (GitHub #13).
- **The HUD checks your setup when the game starts.** Two Script Hook V .NET installs at once, an old minimap mod, `ViMinimap.asi` or `ViPreload.asi` in the wrong folder, or XtremeTool on Enhanced: it says which in the feed and in `scripts\ViExtras.log`, with what to do (`ViExtras.ini` `[SetupCheck]`; GitHub #32).
- **No more dark edges round light text and icons.** Every texture's see-through edge was black, which the game blends in as a dark rim: on the radio wheel's station and song over a bright sky it looked like a second copy of the text. The HUD's art is built with clean edges now.
- **Bank, jewel store and port icons no longer pile up on the minimap's edge.** They were pinned to the map's frame from anywhere in the city, stacked on top of each other and the N. Now they show on the minimap when you're near, and on the pause map always (GTA6Hud patch).
- **The weapon wheel shows real ammo for every gun.** Every gun but the one in your hand read "0 250", and the extinguisher "0 2000": now a gun shows a full clip and the rest, and a weapon without a magazine shows its total (GTA6Hud patch).
- **The waypoint marker goes away during WASTED** (GTA6Hud patch).
- **Franklin's card on the character switcher no longer has a notch cut out of his shoulder.**
- **GTA's own vehicle name ("Pfister Comet, Sports") no longer shows next to the HUD's vehicle card** (GTA6Hud patch).
- **The wanted box lines up with the status bars on any screen,** 32 px from the edge as GTA VI's HUD sits; on a wider or narrower screen than 16:9 it drifted away from them.
- **Food, drinks and cigarettes run out.** The HUD played the eating, drinking or smoking animation and only then checked whether the item would do anything; when it wouldn't, it never took the item away. A cigarette or a beer for Jason, Lucia or any added character (they have no special ability), a beer with the meter full, or food at full health: the same pack lasted forever. Now an item is used up once you've finished it, whether or not it did anything. That means a sandwich eaten at full health is gone too (GTA6Hud patch, thanks to **ketras666** for the report).
- **One hold-up at a time in the stores.** Aiming at the clerk in a 24/7, LTD or Rob's Liquor started GTA's own store hold-up and the HUD's at once, both pulling at the same clerk. GTA's own now stands aside as soon as you aim at the clerk, so you get the HUD's hold-up only. Leave the store and GTA's own store script comes back as usual. `ViExtras.ini` `[Switches] HudStoreHoldUps = False` brings GTA's own hold-up back (ViExtras, thanks to **ketras666** for the report).
- **The Big Score's Gauntlets get their heist upgrades.** Near a Los Santos Customs the HUD shut GTA's own mod shop so that its own shop, Leonida Customs, could open there instead, and it did that during missions too. The Big Score's Gauntlet setup puts its heist upgrades on in GTA's own shop, so they couldn't go on and the setup couldn't be finished. While a story mission is running, LS Customs is now left to GTA: its own shop works, the HUD's doesn't open, and the garage doors are the game's. After the mission, Leonida Customs opens as before once you've driven out and back in (GTA6Hud patch and ViCustoms, thanks to **xeno** for the report).
- **CUSTOMIZE stays at the Ammu-Nation counter.** After you scrolled past a gun, or bought one with BUY & EQUIP, that gun's CUSTOMIZE option was gone until the scripts started again (a reload or a new game): picking a gun emptied the list of attachments the HUD keeps for the gun before it. Each gun now starts from a list of its own (GTA6Hud patch).
- **The minimap's route no longer swings about next to your car.** GTA's route starts where your car was when GTA last worked it out, a little behind or beside it, so its first few metres point somewhere else on every read: a hook back behind the car, an S off to the side. The minimap drew those, so the line next to your car kinked and swung from side to side while the rest of it held still. The line now runs from your car straight onto GTA's route at the first point 10 m ahead, and follows GTA's route from there as before; a route that turns back (a U-turn) is left as GTA gives it (ViMinimap patch, thanks to **CrazyTrain** for the report).
- **Prompts show the key you bound.** Where the HUD's prompt is for one of GTA's own controls, it now shows the key that control is on in your game's settings, as GTA's own help text does: ENTER at a car (Enter Vehicle, F out of the box), TAKE OUT and PUT IN in a trunk, REV at Leonida Customs and the hold-up's aim. Set Enter Vehicle to E and the car's prompt says E. Keys the HUD had no picture for (F1-F12, mouse 4-8, the numpad, punctuation) have their own pictures now, in his style. The HUD's other prompts are its own keys, which the game's settings don't change, so they show those as before (GTA6Hud patch).
- **The GTA VI barber for Michael, Franklin and Trevor.** At a barber's chair the HUD's barber only ever worked for Lucia and Jason: the original list of the story characters' clothes has no haircuts in it (in GTA6Hud 2.1 too), so the HUD had nothing to offer them and GTA's own barber menu opened. They now get the HUD's barber with the game's own styles: Michael's 5 haircuts and 5 beards, Franklin's 20 haircuts (the Fade's 16 designs among them) and 5 beards, Trevor's 9 haircuts and 6 beards, under the names GTA gives them (thanks to **nullxws** for reporting it).
- **Michael's, Franklin's and Trevor's clothes have pictures in the clothes store.** The VI clothes menu showed a grey number for every piece and colour of theirs; only Lucia's catalogue had pictures. Now each one shows the piece on its own, like hers: 1,170 pictures of the shirts, jackets, trousers, shoes, Franklin's hats and earrings, the outfits, and the barber's hairstyles and beards, made from the game's own models and textures. They're in the vihudfonts pack. A clean shave or a shaved head keeps its number: there's nothing to show (GTA6Hud patch).
- **Jason's clothes have pictures too.** For both versions of Jason the kit points to (jdfinal and Jason Duval Extended Look), in the Jason kit: drag them in with his 4 files. Another version keeps the numbers (GTA6Hud patch).
- **The clothes menu's camera stays put when you turn your character.** Turning him swung the whole store round behind him, so he seemed not to turn at all. Now only he turns, as in the FiveM version (GTA6Hud patch).
- **A clothes stand's prompt sits on its clothes.** TOPS, PANTS and the rest followed you round as you turned; they now stay on the rack (GTA6Hud patch).
- **D-pad Down in the clothes and barber menus no longer opens the character switcher** (ViSwitch).
- **When a character switch doesn't happen, the message says why.** It always blamed a mission or the story, even when the real reason was a wanted level or another mod on the switch key. It now names what stopped it (you're wanted, a mission or a cutscene is running, you're being arrested...), and when nothing did, it points at the key: the HUD switches by pressing F5 (Michael), F6 (Franklin) and F7 (Trevor), and another mod on that key gets in the way. Both install guides' troubleshooting tables have the F5–F7 row too (thanks to **f1lthy555**, whose Trevor was blocked by Swap Main Rides on F7).
- **No more blank pause menu.** The HUD's pause menu is drawn from art in the `vihudfonts` pack. When the game didn't load that pack (it isn't in `dlclist.xml`, another mod brought its own `dlclist.xml`, or NaturalVision Enhanced's `onigiri` doesn't have it), Esc gave a dark, blurred, paused screen with nothing on it. Now, if the art isn't there, GTA's own pause menu opens instead, a feed line says why, and `scripts\Hud\PauseMenu\pause.log` notes it. Once the pack is set up again, the HUD's pause menu is back (GTA6Hud patch, thanks to **HeckGarbage** for GitHub issue #4).
- **Your own cars open for you.** Franklin's Gauntlet, Michael's car and your other cars got the CLONE KEY / SLIM JIM / SMASH WINDOW prompts whenever the game had their doors locked, and forcing your way in counted as a carjack: "Crime reported" and 2 stars. Now a car you've driven before (remembered between sessions), a car you've registered and a car with a personal vehicle blip (your character's own, or one you bought or rented) unlocks as you walk up to it. A break-in only counts as a carjack when someone gets dragged out (GTA6Hud patch and ViExtras, thanks to **aoz.**, **veltrixion_** and **raveen.05** for the reports).
- **Registering a car sticks, and the bank can pay.** A registered car was forgotten the next time you walked up to it and locked again, and only the cash in your wallet could pay, which is never more than $20,000. Registered cars are saved and stay yours, and the fee comes out of your cash and then BuckMe, as at the shops (GTA6Hud patch).
- **Locked cars say what opens them.** An electronic lock (on the dearer cars) needs a key cloner, not a slim jim, and nothing said so, so half the cars seemed to let you slim jim and the rest didn't. Walking up to one now says what it needs and where to get it: a key cloner from a store clerk ($2,500), or free after five cars sold to a fence (GTA6Hud patch).
- **The clerk's menu opens at the counter.** The candy on the counter sits right in front of the clerk, so holding E bought a chocolate instead of opening STAFF MEMBER, where the key cloner is. Now the clerk's prompt shows while you look at the clerk, and the candy's while you look at the candy (GTA6Hud patch, thanks to **veltrixion_** for the report).
- **The minimap goes while the weapon wheel is open,** as it already did for the radio wheel. It stayed up beside the wheel. `ViExtras.ini` `[WeaponWheel] HideMinimap = False` keeps it on screen (ViExtras, GitHub issue #3).

## 2.8.2 (13 November 2026)

### Added

- **Dive shops.** Scuba gear is now something you buy: **$1,500** at the dive shops by the boathouses at the LSYMC marina in Puerto Del Sol, at Paleto Bay and at Millars on the Alamo Sea (the diver on the map). On foot there, **BUY SCUBA GEAR** with E (Square on a controller) pays from your cash, then BuckMe. You buy it once, for every character, and from then on **DIVE** comes up when you swim over deep water. Swim out there without it and the feed tells you where to get it. `ViExtras.ini` `[DiveShop] Price` sets the price, `[Switches] DiveShops = False` closes the shops (ViExtras).
- **The bank and Vangelico icons can come off the map.** `GTA6Hud.ini` `[Heists] MapBlips = False` leaves the Fleeca, Pacific Standard and Vangelico icons off the minimap and the pause map, and the robberies still work. Before, only `[Heists] Enabled = False` took them off, and that turned the robberies off too. The port containers icon stays (GTA6Hud patch).

### Fixed

- **WASTED looks like GTA VI's.** Matched frame by frame against GTA VI footage. The word was red, a little small and outlined; it's now GTA VI's flat light grey, without outline or shadow, its size (about a third of the screen wide, worked out for your screen's shape) and in its place. Around it: a darker red-brown picture with dark edges, a slight wide-lens bend, the body in focus and the rest soft, seen from a low camera near the body. And it ends like GTA VI's: the picture goes black under the word, the word turns red on the black, then fades. `ViWasted.ini` has a setting for each: `[Wasted] Colour`, `RedFadeOut`, `[Screen] WordWidth`, `Outline`, `Wash`, `Vignette`, `LensDistortion`, `DepthOfField`, `Camera = fivem` for the old camera. BUSTED gets the new picture and keeps its own camera (ViWasted).
- **Replaying a mission no longer loads forever.** Picking a mission under REPLAY MISSION in the pause menu brought the HUD's pause menu back behind the replay's black screen, where it paused the game, so the replay never finished loading (pressing Backspace got it going). The HUD's pause menu now stays closed while GTA starts a replay, and closes itself if a replay starts while it's open (GTA6Hud patch).
- **The minimap comes back by itself after a long loading screen.** After a mission replay's loading screen the minimap could stay gone until you tabbed out of the game and back: it had switched to a backup window that can't show over fullscreen, and only tried drawing inside the game again after a gap. It now tries again every couple of seconds while the game is running (ViMinimap patch).
- **No second, empty minimap in story missions.** Many story missions switch GTA's own radar back on every frame (Complications does it all through), and it showed up beside the HUD's minimap as a dark box with its own icons and arrow, most clearly on an ultrawide screen. The HUD now puts GTA's own radar, its big map and its golf map off the edge of the screen (in `update.rpf`'s `frontend.xml`), so nothing a mission does can bring it back. The HUD's minimap is unchanged.
- **A crash a few seconds after loading in.** When the minimap set up its font, Windows loaded its font engine (DirectWrite) with the game already running, and once in a while the game crashed right then (`0xc0000374` in `ntdll.dll`). The new `ViPreload.asi`, next to `ViMinimap.asi`, loads the font engine when the game starts instead. It runs no code of its own.
- **On Demand can no longer close the game as your first song starts.** To play your music, Windows picks a decoder for it, and while it does, it checks for codecs installed from the Microsoft Store. That loaded three more parts of Windows with the game already running, the same way the font engine was loaded above, and the game could close right then. `ViPreload.asi` now loads those three when the game starts too.
- **No crash when GTA reloads the game**, as when you leave a mission replay or load a save. Script Hook V .NET stops every script then, without waiting for one before the next, so each one's "Aborted script" line was written to its console at the same moment as the others. Its console can't take two lines at once, and the error that caused closed the game (an `ArgumentException` in `SHVDN.Console.AddLines`, in Windows' event log). The HUD now leaves Script Hook V .NET's console out while the scripts stop: the lines still go to `ScriptHookVDotNet.log`, and `ViExtras.log` says when it did this. The console is back after the reload (ViExtras).
- **DIVE takes you diving.** Swimming over deep water, **DIVE** (H, or Square on a controller) only changed four pieces of clothing, by the same numbers for every character: where a character had no such piece (in some missions, for one) nothing went on, and where it did you stayed on the surface in a tank, with the clothes on for good. Now it puts on the game's own scuba gear for the character you're playing, turns on GTA's diving, and takes you under. Back on land or in a boat for a few seconds, the gear comes off again; gear a mission gave you is left alone, and there's no DIVE while you already have some on. DIVE now needs scuba gear you've bought at a dive shop (below) (GTA6Hud patch).
- **No dealership cars in mission scenes at Simeon's.** The cars for rent and for sale on Simeon's lot stayed there during story missions, so in Complications Simeon stood inside one. During a story mission or a cutscene the lot is now left to the game, and its cars come back afterwards (GTA6Hud patch).
- **Cars no longer get softer with every reload (Legacy).** The HUD's driving feel (`GTA6Hud.ini` `[Driving] Handling`) changes each car model near you: softer suspension, less body roll, dents more easily. When the scripts stop, as when you load a save or leave a mission replay, it puts the models back. But it only put back the models it found a car of around you right then: every other one stayed changed, and after the reload those changed values were taken for the originals and changed again. So cars got softer and broke more easily with every reload, until you restarted the game. Every model it changed now goes back, whether or not a car of it is around (GTA6Hud patch, thanks to **90n3** for the report).

### Guides

- **The game-update check no longer warns players on today's game.** The warning about game updates at the top of the Enhanced guide (and its four translations) told you to compare `GTA5_Enhanced.exe`'s File version with "Supported patches" on the Script Hook V page, and to wait if yours was newer. That page lists `1.0.1158.13`, while the current game is `1.0.1158.16`, which Script Hook V runs fine. So everyone on the current game was told Script Hook V might not work yet. The check now goes by what Script Hook V itself says: an "unknown game version" message means wait for a new version; "Success, game version is" in `ScriptHookV.log` means it works, even if the version it names is older than yours.

## 2.8.1 (10 November 2026)

### Added

- **The slim jim is a weapon too.** Once you own a slim jim it also sits on the weapon wheel's MELEE ring, with its own icon: he holds the strip and swings it with the crowbar's moves, but it hits about as hard as a punch. The weapon and the slim jim are one thing: buying the slim jim gives you the weapon, it comes back if a trainer or an arrest takes your weapons, and the door prompt's SLIM JIM still works the same way. The weapon is new in the vihudanims pack. `ViExtras.ini` `[Switches] SlimJimWeapon` turns it off, and `[SlimJim] WeaponDamage` sets how hard it hits.

### Fixed

- **The key cloner's third hit.** After two hits the pink fill covered most of the dot's path, and the pink window was drawn under it in the same pink, so on the third try the window was usually hidden. The window is now drawn on top of the fill, in white where the fill is under it. The dot also no longer speeds up for the third hit: it moves as fast as for the second (thanks to **ilie_deviza** for the report).

### Changed

- **The cloned key's dial-up is quieter.** `[ClonedKeys] Volume` in `ViExtras.ini` is now 25 (it was 100).

### Guides

- **A warning about game updates.** The Enhanced guide (and its four translations) now says near the top that a GTA V update can stop Script Hook V, and with it the HUD and other mods, until Script Hook V's maker puts out a version for it, and that reinstalling the HUD or the game won't help. It shows how to compare the game's version (`GTA5_Enhanced.exe` â†’ Properties â†’ Details) with "Supported patches" on the Script Hook V page, says SHVDNE, OpenRPF and other `.asi` mods can need an update too, and to get updates only from the pages the guide links. The "unknown game version" row points to it.

## 2.8.0 (6 November 2026)

### Added

- **Sit anywhere.** Stand still facing a bench, a low wall, a ledge, a railing or a drop, and SIT comes up over it on the HUD's own walk-up prompt (E / d-pad right): you sit there with one of the game's own seat animations, legs over the edge at a drop. On a bench, a chair or a bus stop's seat you sit on the seat itself, where the game's own people sit, with their pose. A wall taller than you gives LEAN instead. E again (STAND UP) or walking off gets you up, and so does getting hurt or a new star. It doesn't come up on ATMs, vending machines, pumps or parking meters, or with someone right in front of you. It's a port of **Invalid0190**'s dynamic-sit for FiveM (MIT). `ViExtras.ini` `[Switches] Sit` turns it off, and `[Sit]` has the rest.
- **People walking their dogs, as in GTA VI.** Now and then a local's big dog stops and poops (with Chop's own squat and effect), and its owner waits, walks over and bags it, or looks around and leaves it there. Punch an owner who has a bag in hand and they drop it, bouncing away with the game's own physics. They square up to fight you, and take a punch or two without going down for good: the first three punches do them no harm (they still reel and stagger), and dog walkers and anyone you hit with poop get more health, no critical hits, no knockouts and no writhing on the ground. Walk up to the bag and press E (d-pad right) to pick it up: it's a **Poo Bag**, a new thrown weapon in the wheel (up to 10), aimed and thrown like the snowball. It bursts on whatever it hits first with the snowball's puff, in brown, and leaves a brown splat; a person it hits recoils, looks down at their clothes in disgust, retches, then turns on you with an angry gesture and an insult before coming at you or running, all on their feet. Hitting a cop with it gets you one star. GTA V has few dog walkers, so a few people on the pavement get a dog of their own, out of sight and by day. The bag, the poop and the Poo Bag weapon are new in the vihudanims pack, with its own wheel icon. `ViExtras.ini` `[Switches] DogPoop` turns it off, and `[DogWalkers]` has the rest.
- **Hostages in bank and Vangelico robberies.** In the six Fleecas, Pacific Standard and Vangelico, aim at a customer or teller and hold E: they go down on their knees with GTA Online's heist hostage animations (kneeling, flinching while you aim at them, cowering under fire), and they can no longer phone the police. The police outside wait 90 s before they storm in; each hostage adds 60 s, and hurting one brings them in at once. Look at a hostage without aiming and hold E to let them go (they run, and the police wait 45 s longer). Aim a pistol at one and hold E to hold them in front of you as a human shield, with the Doomsday Heist's animations: police near you aim but hold their fire, and E lets them go. `ViExtras.ini` `[Switches] Hostages` turns it off, and `[Hostages]` has the timings.
- **Tellers and customers in the Fleecas.** Story mode leaves the six Fleecas empty, and a robbery only has the people already inside as its witnesses, so a bank robbery had nobody to cower, call the police or take hostage. Each Fleeca now has two tellers behind the counter and three customers in the lobby while you're near; Pacific Standard and Vangelico already have their own. `[Switches] BankCustomers` in `ViExtras.ini` turns them off.
- **Cloned keys dial up.** A car you cloned the key of with the key cloner now plays the cloner's dial-up as you get in and as you get out, like a phone key (thanks to **ROMAN2K** for the idea). Other cars stay quiet. `ClonedKeySound` in `[Switches]` of `ViExtras.ini` turns it off, and `[ClonedKeys] Volume` sets how loud.
- **On Demand shuffles your music.** Your own stations played their songs in name order, starting from the first one every time you started the game, so you heard the same few songs over and over. Now each station plays its songs in a random order, every song once before any comes round again, and starts on a random one. Set `CustomMusicShuffle = False` under `[Radio]` in `ViExtras.ini` for name order.

### Changed

- **The police lights only show while you're wanted.** The red and blue glow at the screen's edge and the arrow pointing at the police came up for any police car near you with its siren on, even when nobody was after you, and for the police car you were driving yourself, so it looked like a bug. Now they only show while you have stars, and never for your own car. `ViExtras.ini` `[PoliceLights] OnlyWhenWanted = False` brings back the lights for every siren near you.
- **Honor goes to 1000.** It ran from -100 to 100; now it's -1000 to 1000 and every deed still moves it by the same amount, so building it up (or breaking it) takes ten times as long. The angel and devil badges come at 400 and -400, the ranks moved with them, and the honor people react to counts as its share of the way to the top or bottom. Your honor so far stays as it is. `ViExtras.ini` `[Honor] MinHonor` / `MaxHonor` set the range.
- **Gangs come for you once, and muggers less often.** After you crossed a gang at one of its hangouts, it held a grudge for 30 minutes, and every street event near its turf could be another drive-by: on Vespucci Beach the Lost MC's vans pulled up four times in 12 minutes. Now one drive-by settles it, until you cross them again. Muggers come half as often and never within 10 minutes of the last one. `GTA6Hud.ini` `[World] Muggings = False` or `DriveBys = False` still turns either off.
- **BuckMe is your character's own bank account in GTA.** It was a number in `Save\buckme.txt`, one for all three characters, written the moment money went in: trainer money over the wallet limit, or an ATM deposit, stayed after you quit without saving, and loading an older save didn't take it back (thanks to **3onet** for reporting it). Now everything a character has, wallet and BuckMe together, is the game's own money, which the game keeps in your save. The HUD only remembers how much of it is in the wallet. So BuckMe goes back with a save you don't keep, Michael, Franklin and Trevor each have their own (Lucia and Jason use their host's), and the game's own shops, missions and pickups use the same account. Muggers still only get your wallet. The first time you play, the old `buckme.txt` balance moves into the account of the character you're playing, and the feed says to save the game to keep it. If you quit without saving, rename `scripts\Hud\Save\buckme_before_bank.txt` back to `buckme.txt` and it moves in again.
- **The weapon wheel works like GTA V's on a mouse.** Hold Tab and nudge the mouse toward a weapon to pick it: no pointer on screen, the same way a controller's stick already steers it. Before, a Windows cursor appeared, starting in the top-left corner, and the slot nearest to it lit up straight away. `ViExtras.ini` `[WeaponWheel] MouseSteer = False` brings the cursor back.

### Fixed

- **Your own music can no longer freeze the game.** On Demand opened a new sound output for every song, through Windows' "wave mapper", and the radio wheel's clicks one for every click. In a test the game froze for good the moment On Demand started a song: the mapper and the game's own threads were each waiting on the other inside Windows' sound drivers. Sounds now go straight to Windows' default sound device, without the mapper; the music keeps one output open from song to song, the clicks and the cloned-key dial-up reuse theirs, and no two are ever opened at the same moment.
- **Enhanced: notifications are the HUD's dark cards again, not washed-out grey ones.** Enhanced was loading GTA's own notification movie from `update.rpf`'s `scaleform_frontend.rpf` (the archive the loading screens go in), not the HUD's from its pack. The HUD moves the feed with numbers only its own movie understands, so GTA's movie took them as each card's background colour. The Enhanced package now puts the HUD's notification movie in that archive too, as the Legacy one has since 2.7.2.
- **The robbery drill works.** Drilling a vault door, a gate or a van's lock showed the prompt and then did nothing. On mouse and keyboard the drill's speed only came from the mouse wheel, starting at zero, so holding W or clicking never drilled; the drill screen called methods that only the Online version of the game's drill picture has, so it never moved; and its sounds were asked for once and usually not loaded in time. It's now GTA Online's own Fleeca drill: mouse forward and back (or the left stick) push the bit, the left mouse button (or RT) spins it, and its drill screen, sounds, sparks, overheating, the four pins and the camera over your shoulder are the game's. Each target takes as long as before at full speed.
- **A Fleeca vault door opens once it's drilled.** The robbery played GTA Online's door-opening animation on the bank's own door, which can't move with it, so the door stayed shut after "drilled through". As in GTA Online, the heist's own vault door now takes its place and swings open. Ten minutes after the robbery, once you're out of the bank, the bank's own door is back and shut.
- **The vault drill goes on the door's handle.** It aimed at the door's hinge; the prompt and the drill are now on the five-spoke handle.
- **Two robbery prompts in reach no longer cancel each other.** With the vault's handle beside the alarm keypad, both DRILL THE VAULT and DISABLE ALARM showed and each reset the other's hold, so neither ever filled. Now only the one nearest the middle of the screen shows; look at the other to use it.
- **The robbery panel no longer sits under the drill's controls.** ALARM, WITNESSES, CAMERAS and BAG go up while a row of controls (DRILL, SPEED, STOP, or a hostage's LET GO) is showing at the bottom right, so the two don't overlap.
- **The drill overheats more slowly.** Pushing the bit past where it cuts heats it at 60% of GTA Online's rate, so it jams after about 3 seconds of pushing too far instead of under 2.
- **No more deposit boxes in bank robberies.** A Fleeca robbery ends once the vault's cash trolley is in the bag. The inner gate in front of the box room stays open, as the bank has it, so the robbery no longer asks you to drill an open gate.
- **Pacific Standard's gates are locked for the robbery.** Its security gates and safe gates start shut and locked, and drilling one swings it open.
- **The clothes shop's dark edges no longer cover the menu's text.** The vignette round the clothes, barber and locker menus was drawn by Script Hook V, which draws over everything the game has drawn, so the store name, the item card and the controls along the bottom were darkened with it and hard to read. It's now the pause menu's vignette, the same shape, drawn by the game under the menu (thanks to **3onet** for reporting it).
- **The ATM says why the amount won't change.** With your wallet already at its limit (`[TopRight] WalletCap`, $20,000), there's nothing a withdrawal can move, so the amount stayed at $0 and the arrow keys seemed broken. The amount screen now says "Your wallet is full", "There is no money in your account" or "You have no cash to deposit" (thanks to **3onet** for reporting it).
- **No TRUNK during missions.** GTA6Hud's TRUNK prompt came up at the back of any stopped vehicle, missions included, where it got in the way (at Blitz Play's armored truck, the camera stayed stuck on it). It now stays off while a mission is running, and a trunk left open closes when one starts.
- **The trunk's title no longer sits under the ammo.** TRUNK and its space used now go below the stars, cash, ammo and gun in the top-right corner, however many of them are showing.
- **Weapons in a car's trunk no longer vanish.** The trunk took a gun out of your hands before it was saved, and a save that failed (a game in Program Files that Windows won't let write to its folder, or a car with no plate) went unnoticed, so the gun was gone next time you played. Now a gun only leaves your hands once the trunk is saved; if it can't be, it stays with you and the feed says why. A car that isn't yours is kept by the game while its trunk holds weapons, instead of being cleaned up with them inside, and is let go once it's empty. Guns also come back with the attachments and tint they went in with (GTA6Hud's trunks only kept the gun and its ammo).
- **An update that didn't take effect fixes itself.** Script Hook V .NET runs every script from a copy in Windows' cache and only copies a DLL again when its date changes, so an update whose DLL kept the same date went on running the old copy, and players had to delete `%LOCALAPPDATA%\assembly\dl3` by hand (no package can reach that folder). Once per start the HUD now compares each of its scripts it's running with the DLL in `scripts`; when one is an old copy, it renews that DLL's date so the next start copies it again, and the feed says to restart once. If Windows won't let it, the feed gives the manual steps. `ViExtras.ini` `[CacheCheck] Enabled = False` turns it off.
- **The camera no longer stays on Trevor's bike when he jumps onto the train.** Camera weight, the dip the camera takes when a vehicle lands or crashes, now stays out of missions, as the crash cameras already did. Missions run their own cameras and move you from one vehicle to another, and a dip running across the jump left the view on the bike (thanks to **portugarlk** for finding it). `ViExtras.ini` `[WeightedCam] SkipInMissions = False` brings it back in missions.
- **The wanted stars hold still in a chase.** They're white while the police can see you and flash once they lose sight of you, but "can see you" was one line-of-sight test per cop every 300 ms, and in a chase it failed and passed from one look to the next (a lamp post or a car between you, the nearest cop just out of range), so the stars kept switching between white and flashing. They now stay white for 2 seconds after the last look that saw you, and only flash once the police have really lost you (thanks to **GrandHaven** for reporting it). `ViExtras.ini` `[WantedStars] SightHoldMs` sets how long.
- **Police patrols no longer park for hours.** The patrols GTA6Hud sends cruising round you after a chase are kept in the world on purpose, and their driver is told to drive around only once, when the car appears. When GTA6Hud's police brain cleared that order (it does at the end of a chase, and when a patrol passes close while the police still remember you), or a crash left the driver out of his car, the patrol sat where it was until it was destroyed (thanks to **GrandHaven** for reporting it). Now, while you aren't wanted, a patrol car that has stood still for 10 seconds is sent cruising again, and one that still won't move, or whose driver has left the car, is let go: the game takes it away once it's out of sight. `ViExtras.ini` `[BountyPatrols] KeepMoving = False` leaves them as they were.
- **`ViExtras.log` no longer blames Enhanced for the notifications on Legacy.** Script Hook V .NET 3.9.0 on Legacy is missing the same `Notification.PostTicker` call as Enhanced, so ViExtras posts GTA6Hud's notifications there too, but its log line said "Script Hook V .NET Enhanced" either way. It now names the missing call without naming a version.

### Guides

- **"Blocking script!" for GTA6Hud.** Both install guides' troubleshooting tables (and the four translations) have a row for a `ScriptHookVDotNet.log` that says GTA6Hud was "terminated because it caused the game to freeze too long". Script Hook V .NET stops a script that spends more than 5 seconds in one tick, and the HUD loads its pictures, sounds and settings in its first tick, while the game is still loading, which on a slower PC or a hard drive can take longer. The row says to raise `ScriptTimeoutThreshold` in `ScriptHookVDotNet.ini` to `30000`; failing that, to install again, and to send `scripts\GTA6Hud.perf.log`, whose STUCK line names what the HUD was busy with.
- **The `dl3` cache step only where it helps.** It's gone from the Script Hook V .NET rows, the "Blocking script!" rows and "Updating by hand" in both guides and the translations: a new or swapped DLL has a new date, so Script Hook V .NET copies it again by itself. It stays in the "still acts like the old version" row, as the fallback when the HUD can't fix that itself.
- **"ScriptHookVDotNet.asi" failed to load.** Both install guides' troubleshooting tables (and the four translations) have a row for an `asiloader.log` that says this. Then Windows itself couldn't load the file, so none of the HUD's scripts start, and a fresh copy of the game doesn't help. The row lists what the file needs from Windows: .NET Framework 4.8 and the Visual C++ Redistributable (x64), an antivirus that lets it through, and `ScriptHookV.dll` next to the game's exe.

## 2.7.3 (2 November 2026)

### Added

- **An uninstaller for the loading screens.** `GTA-VI-Inspired-HUD-Uninstall-LoadingScreens-Legacy.oiv` (OpenIV, to the mods folder) and `GTA-VI-Inspired-HUD-Uninstall-LoadingScreens-Enhanced.oiv` (the OIV Package Installer), in `extras/` on GitHub, take the VI loading screens off again and put the game's own back, whether they came in their own package or (up to 2.6.4) inside the HUD's. They put back Rockstar's own movies, unchanged (the landing page and loading screens; on Enhanced the loading screens only) and delete the VI pictures. The HUD stays, and so does its notification movie on Legacy. Before, the only way was to put the game's whole `scaleform_frontend.rpf` back by hand, which is still in the guides. "Already have them, and want the game's own back?" in both install guides has the steps.

### Fixed

- **Enhanced: taking the pump's nozzle no longer crashes the game.** The hose was made the moment the nozzle was taken, in the same frame the game was asked to load rope textures. When it was the first rope of the session (they weren't in yet), attaching it crashed GTA V Enhanced (an access violation in `ATTACH_ENTITIES_TO_ROPE`). The textures are now asked for as soon as you're at a pump, and the hose waits for them.
- **E works for the game's own prompts again.** Since 2.7.2, on foot, E did nothing at any of the game's own prompts: wardrobes, barbers, the strip club, the gym, prompts in missions. The pump's nozzle checked E every frame through GTA6Hud's own key check, which takes E (and Enter) away from the game for that frame, wherever you were. It now only does that at a pump or with the nozzle in your hand.
- **The gym: push-ups, sit-ups, the bench and the bars.** Push-ups and sit-ups went down, then the set was cleared mid-way with "Cannot do that here.": it waited 3 s for a check that stays off while the exercise starts. It now counts from the first move, and waits up to 8 s (time to walk to a bench). Chin-ups started at the bar's own base, facing the way the bar does, which hung you chest-deep in the sand, on the wrong bar of the three-bar frame and facing away from it. They now start at the game's own spot on each bar (its scenario point, which Muscle Beach's gym-goers use), facing it: the single bars, the frame's tall bar and the pull-up station in the weights pen. The bench press stood you in the bench and played nothing: the game's bench-press scenario only plays for its own gym-goers, who are handed a barbell. It's now offered on the benches that have it (prop_muscle_bench_03; the others are other machines): a short fade puts you on the bench with its barbell, pressing with that scenario's own rep, and X fades you back to where you stood. A bench a gym-goer is on says "Someone is using that."
- **Installing or updating takes an old minimap off.** An older minimap plugin (`MiniMap.asi`, `MiniMapHudPresent.asi` and `scripts\MiniMap.dll`, from an older install or another 3D minimap mod) loaded beside the HUD's `ViMinimap.asi`, so two maps drew over each other and the icons flickered. The HUD package now deletes them, after everything else it does. It also deletes what GTA6Hud 2.1 installed that no version has used since: a lighting file, its two music tracks and six bundled songs (with GTA6Hud's muffled copies of them); the uninstaller deletes those too. 2.1's Lucia packs stay, since the guides have you put your own Lucia in that same `luciaped` folder.
- **`ViExtras.log` shows the version you're playing.** It never started afresh: each session added its own lines at the bottom, so its first line, which the guides say to check after an update, was the oldest session's version, and the file only grew. It now starts empty each time the game loads, its first line this session's version, and keeps the last session's beside it as `ViExtras.prev.log` (for a crash reported after the game was started again). `ViCustoms.log` does the same. In both guides, an older version on that line now says the new files didn't go in.
- **`GTA6Hud.perf.log` no longer blames the radar for other crashes.** After a crash, the next session's perf log names the part of the HUD the game ended in. The HUD marked each part as it began and never cleared the mark, so a crash after a frame's last part, in another script, another mod or the game itself, was put on that last part: "previous session ended inside: RadarVisibility". Now the end of each frame says so ("previous session ended between the HUD's frames"), and the start of a frame and the drawing at its end have marks of their own (`tick`, `SceneDraw`).

### Guides

- **Script Hook V .NET's new files.** Its nightly download changed this week: since nightly 196 it needs `ScriptHookVDotNet.dll` as well, and since 199 its `.asi` is called `ScriptHookVDotNet-Loader.asi`. Step 3 of the Legacy guide still listed the old four files, so with today's download Script Hook V .NET didn't start and nothing of the HUD's scripts ran. It now lists the five files, says to delete an old `ScriptHookVDotNet.asi`, and the "HUD doesn't show" row mentions a missing file. The Enhanced guide's SHVDNE is unchanged; Step 3 and the "closes by itself" row now say to delete the normal version's `ScriptHookVDotNet-Loader.asi` and `ScriptHookVDotNet.dll`, which "Replace" doesn't overwrite.
- **VStancer on Enhanced.** The Enhanced guide's troubleshooting table has a row for the game closing a few seconds after you start driving, often in a mission, with ikt's VStancer installed. VStancer 0.4.0 is made for Enhanced 1.0.1013 and closed the game on 1.0.1158; without it, missions played normally. The row says to take `VStancer.asi` out until an update lists your game version. The HUD doesn't change wheels or suspension on Enhanced.

## 2.7.2 (1 November 2026)

### Added

- **Fill up with the pump's nozzle, as in FiveM.** At a gas station on foot, **E** at a pump takes its nozzle, on a hose back to the pump. **E** at a car's fuel cap puts it in, and the tank fills on the vehicle card's gauge while you pay as it goes in, at the same price as the SERVICES menu (`GTA6Hud.ini` `[FuelStation]` `FullTankCost`). It stops by itself when the tank is full or your cash runs out. **E** at the cap takes it out, and **E** at the pump hangs it up. Walk or drive further than the hose and it comes off. The SERVICES menu still works from the car. `FuelNozzle` in `ViExtras.ini` `[Switches]` turns it off; `[Nozzle]` sets how fast it fills and how long the hose is.

### Fixed

- **Legacy: notifications clear of the minimap.** On Legacy GTA's notifications stayed in the minimap's corner, under the 3D map, whenever it showed. GTA loads its notification movie for the loading screen, from `update.rpf`, before the HUD's packs, so the HUD's own movie (the one that hangs the cards at the left, where the wanted box goes) was never the one on screen, as it is on Enhanced. The Legacy HUD package now puts the HUD's movie in `update.rpf` too, and the cards hang at the left on Legacy as well. Took the game's own loading screens back? Install the HUD again afterwards (your guide's "Optional: VI loading screens").
- **Minimap icons stay up when you get close.** The minimap hid any icon or blip one of its 3D buildings stood in front of. Shops and other places sit in or against their own building, so as you walked up, the building rose on the minimap and covered its own icon. Icons and blips are now drawn over the buildings, as GTA's own minimap draws them; the route still goes behind them (ViMinimap patch).
- **One pink marker for a mission.** GTA marks a mission's objectives with yellow blips, and the minimap drew them in that yellow, next to the pink circle at the end of the pink mission route. When the objective was more than 80 m from the road (in a park, up a hill, across a big lot) that made two markers. The pink circle now sits on the objective itself, its yellow dot comes off, and any other yellow mission blip is drawn pink. Waypoints stay teal (ViMinimap patch).

### Guides

- **Every script fails at once.** The Legacy guide's troubleshooting table has a row for a `ScriptHookVDotNet.log` where every script, the HUD's and other mods' alike, says "Failed to instantiate script" with a NullReferenceException. Script Hook V .NET's own files are then mixed up (a leftover copy, or files from different downloads), and the row says how to reinstall it cleanly.

## 2.7.1 (31 October 2026)

### Added

- **Stamina rings on the minimap.** While you sprint, thin white rings go out from your marker, as in the FiveM version: a new one every 0.4 seconds, each fading out as it grows, so two or three are out at once, and the last is gone about a second after you stop. `StaminaRings = 0` in `MiniMap.settings` turns them off (ViMinimap patch).
- **The minimap is seen from your height.** On a roof the city falls away below you, and under a parachute it shrinks, as in the FiveM version; the building you're on sits under your marker. Helicopters and planes keep the minimap's own zoom-out instead. `HeightCamera = 0` in `MiniMap.settings` keeps the view on the ground (ViMinimap patch).
- **The GPS route on foot.** The minimap now draws the route, and the distance left, on foot too, not only in a vehicle (ViMinimap patch).
- **A waypoint on a place shows the place.** Set the waypoint on a shop, a garage or any other place with a picture, and the minimap shows that place's picture where the waypoint pin would be (inside the ring in a vehicle), instead of the place's icon and a pin on top of each other (ViMinimap patch).
- **Lane lines and haze.** The minimap draws lane lines on the roads, and the top of the map pales toward the horizon, as in the FiveM version. `Lanes = 0` and `Haze = 0` turn them off (ViMinimap patch).
- **Dusk and dawn.** The minimap now darkens gradually from 7:30 pm to 9 pm and lightens from 5 am to 6:30 am (around `NightStartsAt` and `DayStartsAt`), instead of switching at 8 pm and 6 am. `DuskDawn = 0` brings the switch back (ViMinimap patch).
- **The wanted colour fades.** While you're wanted, the minimap's red and blue now fade into each other, and the colour fades away when it's over, instead of switching at once. `WantedFade = 0` brings the switch back (ViMinimap patch).
- **Maps for world map mods.** If you play on a map mod that replaces Los Santos and you have its map pictures in `scripts\ViMap`, the minimap draws them (with a night set after dark, if there is one) and the pause map shows the map mod's own radar tiles, so both match the world you're in. The HUD doesn't come with any pictures; without that folder nothing changes. The area the pictures cover is `[MapPictures]` in `GTA6Hud.ini` (`Enabled = False` always shows the HUD's own maps). With the pictures, the minimap is seen from twice as far out (`PictureZoomOut` in `MiniMap.settings`), and Z / D-pad down zooms it out further for a moment. Thanks to **GAVRA** (`@loodygawra`), whose VI map support and map pictures showed how (GTA6Hud and ViMinimap patches).
- **An uninstaller.** `GTA-VI-Inspired-HUD-Uninstall-Legacy.oiv` (OpenIV, to the mods folder) and `GTA-VI-Inspired-HUD-Uninstall-Enhanced.oiv` (the OIV Package Installer), in `extras/` on GitHub, take the HUD off again, the same way it went on, and only the HUD: the scripts, `ViMinimap.asi`, the three packs and their lines in `dlclist.xml`, from whichever version you have. Your other mods stay. It leaves your progress (`scripts\Hud\Save`), the logs, the files other mods use too (`LemonUI.SHVDN3.dll`, and the `MiniMap.*` data the standalone GTA VI MiniMap mod keeps in the same files), the higher `gameconfig.xml` limits (other mods may need them) and the loading screens (the guide shows how to put the game's own back). With NaturalVision Enhanced, NVE's copies of the packs come out by hand. "How to remove the mod" in both install guides has the steps.

### Changed

- **The minimap shows on foot.** It used to show only in a vehicle (or while you're wanted), so the route on foot, the stamina rings and the view from a roof were hidden while walking. `OnlyInVehicle = 1` in `MiniMap.settings` brings back the old way.

### Fixed

- **Shotguns and rifles get their own crosshair.** The HUD's crosshair was the pistol's three ticks for every gun. Now, as in the original HUD, a shotgun shows two brackets that spread with each shot, and rifles, SMGs and machine guns a dot that opens into a ring while you fire. Pistols and the rest keep the three ticks, sniper rifles keep their scope, and in a vehicle it's still the ring and dot. They're drawn from GTA6Hud's own reticle pictures, already in the `vihud` pack, so no pack changes (ViExtras).
- **Leonida Customs takes BuckMe too.** It only looked at your wallet, so with the $20,000 cash limit anything dearer was "Payment declined", however much was in BuckMe. Upgrades and repairs now take your cash first and the rest from BuckMe. The cash limit itself is `WalletCap` under `[TopRight]` in `GTA6Hud.ini`; the install guides now say how to raise it.
- **You can buy businesses with the money in BuckMe.** The wallet keeps $20,000 and puts the rest in BuckMe, but story mode's businesses for sale (the bars, the cinemas, Smoke on the Water, the Golf Club and the rest) only look at your wallet, so they always said you didn't have enough. Now, as in GTA's shops, BuckMe is lent to your wallet while you stand at a business's For Sale sign. If you buy, the price comes out of your wallet first and then BuckMe; if you walk away, the money goes back. Garages, hangars and the other vehicle properties on the phone's websites already worked this way (GTA6Hud patch).
- **The wanted box's star is the same star as the ones above it.** It was always dark red; now it's the corner row's own star in the same state: white while the police can see you, flashing while they chase you, hollow when nobody has seen you yet, red once you've shaken them. It's drawn from the same picture the corner stars use, so no pack changes (ViExtras).
- **Police stations are back on the minimap.** Hiding the police's blips also hid the police stations; they're places, so they show again. Officers, police cars and helicopters are still left off (ViMinimap patch).

## 2.7 (27 October 2026)

### Added

- **The HUD speaks your language.** The HUD's own words now follow your game's language, in every language GTA V has: French, German, Italian, Spanish (Spain and Mexico), Brazilian Portuguese, Polish, Russian, Korean, Japanese, and Simplified and Traditional Chinese. They come from a file per language in `scripts\Hud\Lang`, and lines a file doesn't have stay English. They cover HUD OPTIONS with its rows, the prompts in the world and on screen (ATM, trunk, shops, robberies, wardrobe, gun counter, pause map hints), the ATM's screens, the notifications, the objectives (the mugger, gang turf, races, casing and robbing banks and Vangelico, getting away and stashing the bag), the robbery banners and status panel, the guards' and clerks' lines, the radio's messages, and the wanted box's "The cops are searching for you / and they have your description" (its English is part of the box's picture, so in another language the box is drawn without it and the lines go over it in the game's text); ON / OFF stay as they are. Lines with letters the HUD's own fonts don't have use the game's text, so Polish, Russian, Korean, Japanese and Chinese read in the game's font. Prices, counts and names inside a line are kept as they are. The ATM now falls back to the game's text for letters its own font doesn't have, like the rest of the HUD. `GTA6Hud.ini [Language] Use = Auto` follows the game, `English` keeps English, and a file's name such as `ko` picks that one. `Collect = True` writes every line still in English to `Hud\Lang\missing.txt`, ready to translate (GTA6Hud patch, ViExtras, ViCustoms, ViSwitch).
- **Jason gets the GTA VI clothes shop.** In a clothes store or barber, Jason now uses GTA6Hud's GTA VI-style stands, like Lucia, instead of GTA's own shop menu. They offer his own model's clothes: tops, pants and shoes on the racks, and hairstyles and beards at the barber, each texture as a colour, all free. They're read from whichever Jason model you have, so another model works too (GTA6Hud patch).
- **The slim jim in your hands.** Using a SLIM JIM on a locked car (and on parked cars) now plays its own animation, built on GTA's own break-in. You step up to the front door, bend to the window and work a 50 cm strip into the gap with both hands, thumbs closed round its handle, for as long as the lock takes. Then you pull it out and straighten back up. Before, it was GTA's break-in with empty hands. `[Switches] SlimJim = False` in `ViExtras.ini` brings that back. It needs the updated `vihudanims` pack, which now carries the clips and the strip (ViExtras, vihudanims pack).
- **The slim jim plays like the FiveM version.** At a locked car's door, the choices are now just the button and the name, as in the FiveM version. The dots and the little icons are gone, and the keys are the same as before. Picking the lock is the FiveM version's ring in the middle of the screen. Press the slim jim key once, then hold the left mouse button and drag, or push the right stick. Push **left** all the way and the door opens (the ring turns green). Push **right** all the way and it's the trap: the ring flashes red with ALARM TRIGGERED, the car's alarm goes off and the door stays locked. Both ways fill the same, so the ring won't tell you which one is right. Backspace, Esc or Circle backs out. The parked cars of Waink's jobs use the same ring: press E once, instead of holding it for 3.5 seconds. On a keyboard, the ring now shows the mouse button instead of a controller's R3 (GTA6Hud patch, ViExtras).
- **Key cloning.** At a locked car's door, GTA6Hud's unfinished CLONE KEY — SOON is now **CLONE KEY** on **E** (Square), between SLIM JIM and SMASH WINDOW. It needs a key cloner. On a car with an immobiliser (the cars Waink marks NEEDS KEY CLONER) the slim jim can't work, so SLIM JIM is greyed out there and CLONE KEY is the quiet way in. Cloning is a timing game on the slim jim's ring: a dot sweeps along it, and you press E (or the left mouse button; Square on a controller) while it's in the pink window. Each hit fills a third of the ring and speeds the dot up. Three hits: KEY CLONED, and the door unlocks with no alarm. Three misses: the car's alarm goes off and it stays locked. He holds a phone, the cloner, while you do it. Waink's immobiliser cars use the same game instead of opening on one press. The key cloner is also sold at the store counter now, after the slim jim, for $2,500; selling five cars to the fence still gives you one too (GTA6Hud patch).
- **POLICE LIGHTS can go to 0%.** HUD OPTIONS (hold V) now steps 0 / 60 / 80 / 100 / 120 / 140. At 0% there are no lights at the screen's edge; the direction arrow keeps its own switch (`[PoliceLights] Size = 0` in `ViExtras.ini`).

### Fixed

- **Controller prompts take the button they show.** A few of GTA6Hud's prompts showed one button but only answered to D-pad right: the ATM, the basketball hoop and the key cloner showed Square, and holding a drink showed R1. Now the button on screen works, and D-pad right still does too. Pressing Square there doesn't make you jump, and R1 on a drink doesn't take cover. The car scanner's SCAN prompt now shows R1, the button it has always used, and scuba DIVE works with Square (before, only a keyboard could use it) (GTA6Hud patch).
- **One SMASH WINDOW at a locked car.** Walking up to a locked car showed GTA6Hud's "F SMASH WINDOW" marker over it as well as the door's own SMASH WINDOW row (G, Circle on a controller), and F only tried the handle. The marker is gone and the row stays. F at a locked door still tries the handle, and ENTER over an open car is as before (GTA6Hud patch).
- **Text in other languages shows.** The HUD draws its text from its own fonts, which only have English letters (GTA6Hud's menus also have Western European accents). The game's own text comes in your language, though: menu labels, vehicle and street names, Leonida Customs' parts. So a game set to Korean showed "????" on the vehicle card and blank labels in the settings menu, and an accented letter came out as "?" on the vehicle card. Now any line with letters those fonts don't have is drawn with GTA's own text, which has every language the game has, in GTA's wide font where the HUD's is wide and its narrow one where the HUD's is narrow. An objective with such a letter is drawn that way whole, so one line never mixes two fonts. English text looks exactly as before (GTA6Hud patch, ViExtras, ViCustoms).
- **Shops show on the pause map again, whoever you play.** GTA6Hud's map draws at most 180 markers at a time, and it went through them in an order that put clothes stores, barbers, tattoo parlours and Los Santos Customs near the end. On a busy map (a finished story unlocks lots of markers), the zoomed-out map ran out before it got to the shops, while GTA's own map showed them. Mission markers and the legend's places (shops, banks, gas stations and the rest) now come first, and the map draws up to 300 markers (GTA6Hud patch).
- **Masks on Michael, Franklin and Trevor are masks.** The item wheel's MASKS row stepped through everything in the slot where the story characters keep their masks, so a "mask" could be a duffel bag, a backpack, a radio or a harness, and any of them counted as a mask, so shops wouldn't serve you. The row now has only their real masks: Michael's and Franklin's wrestler masks, and Trevor's goggles and respirator, wrestler mask and monster mask, each in its colours. Only those hide your face from the police and witnesses. The story characters' beards and stubble used to count as a mask too, so the police never got their face; now they do. Characters the HUD doesn't know the masks of (like Jason) get no MASKS row, as Lucia already didn't (GTA6Hud patch, ViExtras).
- **Turning the crosshair off under [Crosshair] works.** `Enabled = False` under `[Crosshair]` in ViExtras.ini did nothing while `Crosshair = True` stood in `[Switches]` at the top, so the crosshair stayed. Now a feature with both lines (the crosshair, kill marks, wanted stars and the rest of `[Switches]`) is off when either line says False, and HUD OPTIONS changes both lines (ViExtras).

### Guides

- **The guides in four more languages.** The Legacy and Enhanced install guides and the quick start are now in Korean, Spanish, Brazilian Portuguese and Italian (`INSTALL-LEGACY.ko.md`, `.es.md`, `.pt-BR.md`, `.it.md`, and the same for the others). The English guides and the README link to them. The English ones stay the most up to date.
- **Removing NVE (and keeping the HUD).** The Enhanced guide's NVE section ends with how to take NaturalVision Enhanced out: which files it added (moved to a folder, so it can go back), keeping `xinput1_4.dll`, installing OpenRPF again so the HUD loads from `mods`, and moving a Lucia or Jason pack out of `onigiri`. LWE and Central's "for NVE" builds go with it.

## 2.6.5 (25 October 2026)

### Added

- **More ways to earn honor back.** Losing the police without killing an innocent or a cop is a clean escape (+4; a chase of at least 20 seconds, and not if you're arrested or die). A few minutes with no stars and no bad deeds counts as laying low (+2, a few times a session). Killing someone who was attacking a bystander is standing up for them (+3), and they no longer cost honor. `[Honor] CleanEscape`, `LayLowMinutes` and `DefendBystanders`.
- **The police seeing it makes it worse.** A bad deed a cop can see (a kill, a carjacking, a threat) costs 3 more. `[Honor] WitnessedExtra = 0` turns it off.
- **People back off from a Psycho.** Once your honor is -40 or below (`[Honor] RankPsycho`), or broken, people nearby who see you now and then keep their distance with a word, and some run, more often once you're Shattered. Never on a mission, in a car or while you're wanted. `[Honor] NpcReactions = False` turns it off.
- **Shops on the map as Lucia and Jason.** The game hides the clothes stores', barbers' and Ammu-Nation's map icons for anyone but Michael, Franklin and Trevor, so as Lucia or Jason there were no shops on the map. While you play one of them, each store the game shows no icon for gets one, and they go again when you switch back. `[Switches] ShopIcons = False` leaves the map alone.
- **Jason can change his look.** At any rack in a clothes store or a barber's, **E** opens Jason's look: every part his model has more than one of (hair, beard, top, legs, shoes, gloves...), style by style and colour by colour, read off the Jason model in your game, so any download works (Jason Duval Extended Look has 5 hairstyles, 4 tops, 2 trousers and 2 pairs of shoes). Up / Down picks the part, Left / Right changes it, Enter keeps it, Backspace puts it back. Kept, it's saved (`scripts\Hud\Save\jason_look.txt`) and he wears it from then on. It's his own clothes, so it's free.
- **The money greys when you can't afford it.** As in GTA VI's stores, the money at the top right, its amount and its icon, goes grey while the item you're looking at costs more than you have: in the HUD's own stores (customs, the gun counter and its attachments, the clothes racks and the barber) and in Leonida Customs, which now keeps the money on screen while you shop, as GTA VI does. The game's own shop menus (Michael, Franklin and Trevor's clothes and guns) don't say what the selected item costs, so the money stays as it is there.
- **The money stays up in stores.** GTA VI shows your money the whole time you're in a store, from the moment you walk in. Now it stays at the top right while you're inside a 24/7, a clothes store, a barber's or an Ammu-Nation, on foot. `ViExtras.ini` `[Switches] MoneyInStores = False` shows it only in the store menus, as before.
- **Pet dogs.** Walk up to a dog and **PET** comes up on it (**E**, controller **D-pad Right**): your character kneels and pets it with Franklin's petting of Chop, for a little honor (each dog pays once every 5 minutes). A dog a script owns, such as one in a mission, is left alone. `[Honor] PetDogs = False` turns it off.
- **Eight more switches in HUD OPTIONS.** Hold **V** (or open the pause menu's HUD page): under the mod's other rows are now **CROSSHAIR**, **KILL MARKS**, **VI WANTED STARS**, **WANTED BOX**, **CAMERA WEIGHT**, **BINOCULARS**, **CALMER POLICE** and **MONEY IN STORES**. Each takes effect at once, no restart, and is saved to its line in `ViExtras.ini`'s `[Switches]`. The menu shows 13 rows at a time and scrolls as you go down it, with a thin scroll bar beside it: all 21 at once was more text than the game draws, and the rows at the bottom came out blank.
- **Easy switches at the top of the ini files.** `ViExtras.ini` now opens with `[Switches]`: one plain `True` / `False` line per feature, in groups (on screen, cameras, police, people, honor, skills, cars and gear, radio), each with a one-line note. Everything else (amounts, distances, timings, keys) is below an ADVANCED line you don't need to touch. `GTA6Hud.ini` opens the same way with GTA6Hud's switches people change most (status bars, the pause menu, smarter police, heat, the bounty, the sixth star, street life, carry all weapons, fuel, hunger, the character wheel and more). Every setting reads as before; an older `ViExtras.ini` without `[Switches]` still works.
- **Calmer police.** GTA V's police were on top of you in seconds, and seemed to know where you were even when none of them could see you. Now they take twice as long between sending units and send them from about 300 m away; once they've lost sight of you (the stars grey out), the search stays where they last saw you instead of following you; and staying out of sight for 10 seconds plus 5 a star loses them (25 seconds at 3 stars). Not on story missions, or while RDE or LSR runs the police. `[Switches] CalmerPolice = False` brings back GTA V's police; the numbers are in `[CalmerPolice]`.
- **Switches for stun guns and heists.** `ViExtras.ini` `[Switches] StunGuns = False` leaves the police their own guns, as in GTA V, while surrendering and arrests still work (`PoliceArrests`, the old `StunGunArrests`, turns those off). `GTA6Hud.ini` `[Heists] Enabled = False`, at the top of the file, turns the heists off.
- **The loading screens are their own, optional download.** the GTA VI loading screens (and the start screen on Legacy) are no longer in the HUD package: they're `GTA-VI-Inspired-HUD-<version>-LoadingScreens-Legacy.oiv` / `-Enhanced.oiv`, installed the same way, if you want them. Neither installer can tick off one part of a package, so this is how you choose. Already have them from an older version and want the game's own back? Your install guide's "Optional: VI loading screens" shows how.
- **Bounty patrols only follow fresh trouble.** GTA6Hud's bounty is saved and only drops $500 a game day, and while there's any, its Heat sends police patrols cruising round you, so a game loaded with an old bounty had patrols closing in from the first minute, for hours. Now they only come while you're wanted and for 10 minutes after (`[BountyPatrols] FreshMinutes`). `[Switches] OldBountyPatrols = True` brings back the old way.

### Fixed

- **HUD OPTIONS no longer scrambles `GTA6Hud.ini`.** Flipping one of GTA6Hud's switches (STATUS BARS, KILL CAMERA and the rest) saved the file through Script Hook V .NET, which writes it again from scratch: every comment went, and the easy switches at the top were merged back into their sections. Now only the lines that changed are written (a key the file doesn't have yet goes under its section), and the rest of the file stays as it was. A small change to how `GTA6Hud.dll` saves, and nothing else.
- **No more Chop on the character cards.** Michael's and Franklin's portraits come from the game's switch-wheel picture, which has Chop (upside down) between them, and an edge of him showed on both cards. That part of the picture is no longer drawn at all; the card's backdrop shows there.
- **The minimap's HUD OPTIONS switches no longer wipe the rest of `MiniMap.settings`.** Both of the HUD's minimap savers (the minimap's own, and the HUD menu's day / night, only-in-a-vehicle and search-circle switches) wrote the file again from their own values alone, so `ShowWhenWanted`, the search circle's sizes, `HiddenBlips`, the file's notes and anything else you'd set were lost. Now only the line that changed is written.
- **Legacy: notifications you can read.** GTA's notification cards came out pale, almost white, so their white text disappeared over a bright street. The HUD tells its own notification movie where to hang the feed with numbers sent as the next card's background colour, but on Legacy GTA's own movie is the one on screen, and it took each number as a colour, which no colour is. On Legacy that's no longer sent: the cards are GTA's own dark ones, where GTA puts them (which is where they already were).

### Changed

- **People don't remember you for ever.** Anyone who saw you commit a crime kept it on record for good, and opinions only faded when a character loaded, over days. Memories are now short, as people's are: what someone saw you do is forgotten 10 minutes after they last saw you, opinions lose half every 20 minutes and a neighbourhood's every 30, while you play and while you don't. So people react to you while you're out causing trouble, and stop once you've laid off. `ViExtras.ini` `[Memory] CrimeForgetMinutes`, `FaceHalfLifeMinutes` and `ZoneHalfLifeMinutes` (they replace `FaceHalfLifeDays` and `ZoneHalfLifeDays`).
- **A quieter minimap, like GTA VI's.** The shop, barber, bar, car wash and gas station icons are left off the minimap (the pause map still has them all). `MiniMap.settings` `HiddenBlips` is the list; empty it to have them all back.
- **The wanted minimap, as in GTA VI.** Matched against the footage, the wanted stars beside the minimap once a second across seven clips: GTA VI colours the whole minimap, the 3D buildings keeping their light and shade, under the route and the blips. It's blue for the police's first seconds and while a crime's been reported that nobody has seen you for (hollow stars); red and blue a second each, red first, while the police can see you or are still chasing (white or flashing stars); back to normal once you've shaken them off (red stars); and solid red while you're shooting or holding someone at gunpoint. Ours was a see-through red laid over everything that never flashed (and `WantedTint`, which it needs, was off). Now it's GTA VI's. `MiniMap.settings` `ChaseFlash = 0` brings back the old red tint, `WantedTint = 0` turns it off.
- **Your gun's only at the top right while it's out.** GTA V keeps your last gun as your weapon while you drive, so its picture and ammo stayed up the whole drive. In a car they now show only while you aim or shoot from it (`GTA6Hud.ini` `[TopRight] GunInVehicle = True`, at the top of the file, keeps them up). The gun's picture is a little smaller too (`GunRowH`, `GunMaxW`).

## 2.6.4 (23 October 2026)

### Added

- **Empty balances show grey.** In the money row at the top right, BuckMe's purple icon and the wallet's green one turn grey while that balance is $0, and take their colour back as soon as there's money in it.

### Fixed

- **BuckMe no longer pays out the same money again.** The HUD keeps your cash at $20,000 and moves the rest into BuckMe, which it saves straight away, while the game only keeps your lower cash when it saves. So switching to a character with more than $20,000 put that money into BuckMe again in every session that ended without saving: a character at GTA's maximum cash added $2.1 billion each time. The HUD now notes what it moved (`scripts\Hud\Save\buckme_moved.txt`) and, when it meets the same cash again, only puts your wallet back to $20,000. Money you pick up while playing goes into BuckMe as before. Already have a huge balance? Close the game and set the number in `scripts\Hud\Save\buckme.txt` to what you want.

## 2.6.3 (23 October 2026)

### Added

- **The driving camera has weight.** Land a jump, hit a bump hard or crash, and the camera dips with your car or bike, as hard as the hit, then eases back to your view in about a second, as in GTA VI. It's only in GTA's third-person driving camera, never first person, aiming or looking behind, and your mouse or stick keeps the camera all the way through. The crash camera still cuts in on a big crash. `ViExtras.ini` `[WeightedCam] Strength` sets how far it dips (0.5 for half as far), and `Enabled = False` turns it off.
- **Prompts in the world for more of what you do, and sooner.** The store hold-up's THREATEN and a mugging's ROB now sit on the person, and the counter prompts (Ammu-Nation's WEAPONS, the clothes stands, the fence, the tool shop, the bag stash, the drills) at the shop's clerk or just in front of you. They used to sit at the bottom right of the screen. The game's own "Press E to ..." prompts (shops, barbers, vending machines, the till) come up in the world too, in place of the top-left box. And every prompt comes up sooner: you don't have to look straight at the spot, and a car door's ENTER and break-in choices reach 3.5 m instead of 1.9 m. `GTA6Hud.ini` `[Interact] PromptConeScale`, `GamePromptsInWorld` and `VehiclePromptRange` set these.
- **Greet and Antagonize have voices.** Greeting someone (Y), Michael, Franklin and Trevor say hello in their own voices, and antagonizing (U) gets them insulting, harsher each time, the last one shouted. People answer out loud too (their replies were there but switched off). `ViExtras.ini` `[Memory] PlayerSpeech = False` / `NpcSpeech = False` keep either quiet.
- **Rebalanced Dispatch Enhanced next to the HUD (new, only tested briefly).** We've tried it in one short run on Legacy, so tell us how it goes. While RDE's police run, GTA6Hud's police brain, GTA6Hud's own six stars (and the military they call in) and the stun-gun arrests stay out of their way, and the stars show RDE's level up to six: levels 6 to 10 all light the sixth star. `ViExtras.ini` `[Compat] Rde = False` leaves the HUD as it is.
- **Los Santos RED next to the HUD (new, only tested briefly).** We've tried it in one short run on Legacy, so tell us how it goes. While LSR runs (in RAGE Plugin Hook), it has the police, the crimes and the wanted level, and the HUD adds none of its own: no witnesses, police brain, police memory, heat, six stars or stun-gun arrests. `extras/lsr-stars` has LSR's star pictures redrawn as the HUD's GTA VI stars. `ViExtras.ini` `[Compat] Lsr = False` leaves the HUD as it is.

- **The minimap in helicopters and planes.** The 3D minimap left aircraft out, and since it switches GTA's radar off, flying had no map at all. It now shows in every vehicle, and in the air it zooms out the higher you fly (from about 2x at 50 m to most of the city at 1200 m), whether or not `AltitudeZoom` is on in `MiniMap.settings`. Cars and on foot are as before.
- **The GTA VI loading screens on GTA V Enhanced, with whole pictures on both versions.** Enhanced now gets them too (its landing page stays the game's own). On both versions the Vice City pictures fill the screen: they're Rockstar's whole screenshots (Vice City 01 to 12 from rockstargames.com/VI/media), where they used to be strips cut from the middle. On Legacy his landing page now has a whole picture behind it as well. With NaturalVision Enhanced, copy one file into `onigiri` (see the Enhanced guide).

### Fixed

- **The crash camera hands your view back where it was.** After its slow-motion shot, the driving camera came back tilted a couple of degrees lower than before (more on a bike), because GTA sets a vehicle camera's tilt a little under what it's asked for. It now checks where the camera landed and puts it right.
- **Switching characters works without Lucia.** On 2.6.2, which comes without Lucia, the keyboard and the controller switched nobody (only a story mission's own switches worked). Without her, or Jason, the HUD left switching to GTA6Hud's own wheel, which can't start the game's switch. The HUD's wheel now runs with whoever's in the game.
- **Fewer street fights.** People near you started an argument every few seconds, shouting insults at each other, and four in ten ended in a fight to the death, mostly with bats: 70% of the people on the street carried a knife, bat or crowbar. Arguments now come at least 30 to 60 seconds apart, 15% of them (and of fender benders) end in a fight, and one person in five carries a melee weapon. `GTA6Hud.ini` `[World] ArgumentMinSeconds`, `ArgumentMaxSeconds` and `AmbienceFightChance`, and `[Interactions] MeleeChance`, set these.
- **Cops let you go when your stars do.** The HUD's police give each cop an order of their own (hold you at gunpoint, take cover, cut you off, arrest you) and keep him to it. When your stars went he got his gun back, but the order kept running, so a cop could keep walking up to arrest you, hang around you and draw his gun with no stars. The order now ends as he's let go, and the cop told to arrest you stops when the arrest does, so the police go back to what they were doing.
- **Jason can walk into the clothes stores and Ammu-Nation.** GTA keeps its stores locked for anyone but Michael, Franklin and Trevor, and the HUD only opened them for Lucia. Their doors now open for Jason too (there are no clothes to buy for him there).
- **Switching characters works on a controller.** With a controller the row of cards came up and a character could be picked, but letting go never switched: the check for a rebound F5 / F6 / F7 key read the controller's buttons instead of the keyboard's, so the switch was only simulated, which the game ignores. It now reads the keyboard's key.
- **On Demand switches stations with Left / Right.** In the radio wheel your own stations (each folder in `CustomMusic`) now step with **Left / Right** (the right stick on a controller), as the radio's do, and the **mouse wheel** (D-pad Right / Up) or GTA's next / previous track keys change the song. Left / Right used to change the song, so trying to reach another station only restarted the one playing.
- **Installing the HUD never lowers another mod's limits.** The package set five of `gameconfig.xml`'s limits to the HUD's values, so installing or updating it after a mod with bigger ones (Rebalanced Dispatch Enhanced's are far bigger) cut them down, and the game could crash while loading. It now only raises a limit that's lower than the HUD needs.

### Guides

- **Optional: Rebalanced Dispatch Enhanced** and **Optional: Los Santos RED** in the Legacy guide: the install order, what the HUD leaves to them, and for LSR the settings and keys to change next to the HUD.
- **An old 3D minimap's files.** Both install guides' troubleshooting tables now say to delete `MiniMap.asi` or `MiniMapHudPresent.asi` (and `scripts\MiniMap.dll`) left by another 3D minimap mod or an older install. The HUD brings its own copy as `ViMinimap.asi`, and two copies at once get in each other's way.
- **Switching characters on a controller.** The README, quick start and both install guides now say a controller picks a card with **LB / RB** (D-pad Left / Right is under the thumb that holds D-pad Down).
- **Script Hook V .NET's minimum.** The Legacy guide now says 3.7.0 nightly 193 or newer (it said 3.7 or newer), with a troubleshooting row for the "Unhandled exception in script" / FileNotFoundException an older one gives.
- **NaturalVision Enhanced: the loading screens.** The Enhanced guide's NVE section has a step for copying them into `onigiri\platform\data\cdimages` with CodeWalker RPF Explorer, troubleshooting rows (the game's own loading screens; after a game update), and the file to delete when removing the mod.

## 2.6.2 (22 October 2026)

### Fixed

- **Notifications where the wanted box goes.** 2.6.1's move beside the minimap didn't take: GTA ignores a script moving its notifications, so in a car they stayed under the 3D map. The HUD's own notification movie (in the `vihud` pack) now hangs them at the left, a quarter of the way down, where GTA VI's wanted box goes, newest on top, and moves them under the box while it's up. They stop short of the map and the vehicle card, on any screen shape, so `FeedBesideMapWide` is gone. `ViExtras.ini` `[Minimap] FeedBesideMap = False` leaves them where GTA puts them. With NVE, copy the new `vihud` into `onigiri\dlcpacks` too.
- **World badges stay off the notifications.** The house over a safehouse and your car's badge are drawn over the whole picture, GTA's notifications included, so one could sit on a notification. They're no longer drawn in the notifications' column.

## 2.6.1 (22 October 2026)

### Added

- **The Jason kit.** Jason's download is only his model files, so there was no pack to list in `dlclist.xml`. [GTA-VI-Inspired-HUD-Jason-Kit.zip](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Jason-Kit.zip) is that pack without Jason: drop his 4 files into it, add its line to `dlclist.xml`, and he's on the character wheel. It has no model in it.
- **The Lucia kit.** Like Jason's, a Lucia download is only her model files, with no pack to list in `dlclist.xml`. [GTA-VI-Inspired-HUD-Lucia-Kit.zip](https://github.com/Geckomacabre/GTA-VI-Inspired-HUD/raw/main/extras/GTA-VI-Inspired-HUD-Lucia-Kit.zip) is that pack without Lucia, in two kinds: **A** for a Lucia that comes as 4 files, **B** for one with a folder of parts (the same pack as the HUD's old Lucia, without her). Rename her files to `lucia_s`, drop them in, add `<Item>dlcpacks:/luciaped/</Item>` to `dlclist.xml`, and she's on the character wheel. It has no model in it.

### Fixed

- **GTA's tips show again.** GTA6Hud hid every one of GTA's help boxes (the tips and tutorials at the top left, like "You can now buy properties") and redrew only the ones it has a label for, so the rest only played their sound. A box it can't redraw is now left to the game, and GTA's own box shows. With `GTA6Hud.ini` `[HelpText] Enabled = False`, every box is GTA's own.
- **Notifications beside the minimap.** The 3D minimap switches GTA's radar off, so GTA put its notifications in the minimap's corner, where the map covered them in a car. While the map is on screen they now sit to its right. Wider than 16:9, GTA's notifications are already clear of the map; `ViExtras.ini` `[Minimap] FeedBesideMapWide = True` moves them there too, and `FeedBesideMap = False` leaves them where GTA puts them. *This didn't take: GTA ignores the move. Fixed in 2.6.2.*
- **The minimap's mission circle stays put.** In a mission, the yellow circle of the mission's blip flickered, sometimes jumped far from the mission, and sat on the pink circle at the end of the mission route. The minimap now checks each blip is still the one it found, keeps a dot through the moment between its blip scans, counts a flashing blip as shown, and leaves the route's end to the pink circle.
- **A Lucia or Jason under another model name keeps their own honor.** Honor looked for `lucia_s` and `jdfinal` only, so with another model (`GTA6Hud.ini` `[Lucia] Model` or `[Jason] Model`) their honor was kept under the model's code instead. It now follows those settings.

### Guides

- **Optional: Jason.** Both install guides have a section for putting Jason in the game with the kit: OpenIV on Legacy; on Enhanced, CodeWalker's Asset Converter first, then into `onigiri\dlcpacks` with NVE or `mods\update\x64\dlcpacks` without it. It also covers another Jason model: renaming its files, or setting its name in the kit's `peds.meta` and `GTA6Hud.ini` `[Jason] Model`, and models that come as their own pack.
- **Optional: Lucia.** Both install guides have a section for putting Lucia in the game with the kit, as for Jason: OpenIV on Legacy; on Enhanced, CodeWalker's Asset Converter first, then into `onigiri\dlcpacks` with NVE or `mods\update\x64\dlcpacks` without it. It also covers FiveM-style files (with a `^`), models that come as their own pack, and keeping her own model name.

## 2.6.0 (22 October 2026)

### Added

- **Rob the Fleeca banks, Pacific Standard and Vangelico.** GTA6Hud's heists were in the HUD but never ran. Now they do. Case the place first: walk around without aiming and look at each camera and guard (and a Fleeca's vault door) until a ring fills over it; once you've spotted everything, the place is cased until you rob it. Pull a gun to start, and the line at the bottom of the screen says what's next: smash Vangelico's cases, or at a bank drill the vault (buy a drill at You Tool), grab the cash and drill the deposit boxes. The alarm brings the police on a timer, so get out, lose them and take the bag to a safehouse (STASH THE BAG on the map) to get paid. Guards stand where the game's own people stand, and Vangelico's is the jewel heist's own store guard. The shops keep 2.1's hold-ups.
- **Vangelico is open.** Outside the story, the jewel store is a locked shop front (or boarded up after the Jewel Store Job), so it could never be robbed. Outside story missions, the store the Jewel Store Job uses is now there, with its manageress and customers, and the story's version comes back when you leave. `ViExtras.ini` `[Vangelico] Enabled = False` leaves it closed.
- **No character switching while you're on duty in LSPDFR.** Switching away from your cop mid-shift pulls LSPDFR's character out from under it, so while LSPDFR has you on duty the character wheel (ours and GTA6Hud's) stays shut and the game's own switch keys do nothing. It's back as soon as you go off duty.
- **No witnesses or wanted level while you're on duty in LSPDFR.** On duty you're the police, so what you do isn't a crime to the HUD: nobody runs or phones to report you, people and neighbourhoods don't hold it against you, and any wanted level that lands anyway (a GTA6Hud crime such as shoplifting, or the game's own) is cleared at once. A witness already running when you go on duty is called off. Off duty it all works as before.
- **Carry every weapon, like GTA V (on by default).** GTA6Hud 2.1 lets you carry 2 pistols, 2 long guns (rifles, SMGs, shotguns, machine guns, snipers and heavy weapons), 1 thrown weapon and 1 other, and drops the rest. With **CARRY ALL WEAPONS** on (HUD OPTIONS, hold V; `GTA6Hud.ini` `[Wheel] AllWeapons = True`) you keep everything you pick up, and picking up a weapon never swaps one out. On the weapon wheel's WEAPONS page, Left / Right (D-pad, arrow keys or the mouse wheel) step the highlighted slot through every weapon of its kind, and "WEAPON 2 / 4" shows where you are. Switch it off for the original limit.
- **A game in Program Files gets fixed for you.** Windows lets only administrators change files under Program Files, where the Epic and Rockstar launchers put GTA V, so the HUD couldn't save its settings and saves there (and ReShade couldn't save its own). When the game folder can't be written to, the HUD now says so in the feed, and Windows asks with its administrator prompt to let your Windows user change the game folder. Click Yes once and restart the game, and it stays fixed. Nothing changes if you click No; you're asked again next time. `ViExtras.ini` `[GameFolder] FixAccess = False` stops the question.

- **GTA VI's character switcher.** Hold the character wheel key (Left Alt / D-pad down) and the characters are a row of cards, as in GTA VI: Michael, Franklin and Trevor, then Jason and Lucia side by side with a heart between them. Michael, Franklin and Trevor are GTA V's own switch-wheel portraits, and under each card is that character's honor face (good, bad, broken, or a plain face in between). Q / E or Left / Right pick, letting go switches. `ViExtras.ini` `[Switcher] Enabled = False` brings back GTA6Hud's wheel.
- **Jason on the character wheel.** Like Lucia, Jason isn't included: with a Jason ped in your game, such as [Jason Duval](https://www.patreon.com/u10507693/posts/jason-duval-from-168652433) on Patreon from Lucia's creator or [Jason Duval character from GTA VI](https://mod-hub.net/mod/personazh-jason-duval-z-gta-vi-dlya-gta-5/?lang=en) on mod-hub.net (`GTA6Hud.ini` `[Jason] Model`, `jdfinal` by default), he's on the wheel beside her. Switching to him is the game's sky camera, he borrows the character you came from (his money is theirs, as Lucia's is), and from him you go on to anyone in one flight. He has his own honor.

### Fixed

- **Sniper rifles show their scope.** The HUD's crosshair hid the game's reticle for every gun, and a sniper rifle's scope is part of that reticle, so aiming one showed no scope at all. Sniper rifles now keep the game's own scope, as GTA6Hud does.
- **The stun gun no longer jumps into your hands in a vehicle.** Getting into a car or onto a bike with a stun gun on you, the game kept putting the stun gun in your hands, and swapped it back in whenever it didn't allow the gun you had (a two-handed SMG on a bike). Now a stun gun you didn't pick gives way, for the whole ride, to the gun you held on foot if it can be used there, then your one-handed SMGs and pistols, then the two-handed SMGs. Picking the stun gun yourself is left alone, and getting out gives you back what you held before. `ViExtras.ini` `[CarWeapon] Enabled = False` leaves it to the game.
- **The Los Santos Customs garage doors work as in GTA V.** GTA6Hud hid the doors whenever you were near, so the garage looked always open. They're shut again, roll up as you drive close and back down once you've gone, and stay shut while you're wanted. `ViCustoms.ini` `[Customs] GarageDoors = False` leaves them to GTA6Hud.
- **From Lucia to Michael, Franklin or Trevor in one switch.** Switching from Lucia to anyone but the character you came from flew back to that character first and then switched again. It's now the game's own sky switch, from where Lucia stands straight to the one you picked, wherever the game has them. The character you came to Lucia from stays where you left him, so switching to him later finds him there, not next to Lucia, and the game no longer holds that switch back for several seconds. When the game does refuse a switch, the message no longer blames the story if you've unlocked everyone.
- **Lucia is somewhere when you switch to her.** She's at one of 13 of the game's own street spots, doing what people do there (smoking, leaning, browsing the shops), instead of standing alone in one place. Switch back within a minute and she's where you left her.
- **The map legend tells businesses from stash points.** Properties for sale were listed as STASH THE BAG; they now show as BUSINESSES, and STASH THE BAG is only the heist stash points, while you carry a bag.
- **The radio on a controller steps one station a push.** Held, the right stick kept cycling through the stations; it now steps once each time you push it. Clicking the stick in to mute no longer moves you to the next station as well (which unmuted it again), so the radio goes grey and stays muted.
- **Story missions keep their HUD and their people.** The HUD and minimap no longer vanish while a mission's next cutscene is only waiting to load, and the HUD's hold-ups, gunpoint reactions, conversations, witnesses and police leave a mission's own characters and cars alone, so they don't run off or get arrested mid-mission.
- **The crosshair shows when you lock on.** With Assisted Aim or Traditional GTA targeting, aiming at someone locks on instead of free-aiming, and the HUD's crosshair only came up after the first shot. It now shows as soon as the gun is up.
- **The wanted tells are back.** Since 2.5.5 switched GTA6Hud's police memory off, only the gun could light under the wanted box. The tells now come from what the police saw this pursuit, the way the FiveM version does it: your outfit, your face (unless it's masked) and your car's plate while a cop has eyes on you, a gun you hold in their sight or fired in the last 12 seconds, and the camera when you're wanted inside a building. Change clothes, mask up or swap cars and that tell goes out, and it's all forgotten when the stars are gone. The police still don't come after you again later. They show in two places, as on FiveM: under the wanted box's text, and in a row of red discs under the stars, which GTA6Hud's top-right stack makes room for (it held GTA6Hud's police icons, dark since his memory went off). `ViExtras.ini` `[WantedBox] IndoorCameras = False` leaves the camera out; `GTA6Hud.ini` `[Police] Enabled = False` hides the row under the stars.
- **No more "Lucia … not registered" message when you didn't install Lucia.** She's an optional download, but the HUD's start-up check warned everyone without her for 20 seconds, and told them to reinstall the HUD. It now only warns when Lucia's package is in your game but the game hasn't registered it, and then it names her package (`GTA-VI-Inspired-HUD-Lucia-Legacy.oiv` or `-Lucia-Enhanced.oiv`) instead of the HUD's.
- **No more stripes over Leonida Customs' menu.** Its dark fades are drawn as thin see-through strips, and each overlapped the next by half a pixel, so every overlap showed as a darker line, like a fine grid down the left of the screen. The strips now meet on whole screen pixels.
- **The "Turn Left / Turn Right" hint goes away in Leonida Customs.** With a waypoint set, GTA6Hud's turn hint stayed on screen over the menu; it's held off while the menu is up, like the HUD's other panels.
- **CRASH CAMERA works from the pause menu's HUD page too.** On that page (new in GTA6Hud 2.1) the row stayed OFF and couldn't be switched on, and switching KILL CAMERA there turned the crash camera off. It now works there just like in HUD OPTIONS (hold V).
- **Mk II and other weapons show their pictures on the weapon wheel.** GTA6Hud's art for 25 of them was there but under GTA's own weapon names (`weapon_assaultrifle_mk2.png`), while the HUD looks for Script Hook V .NET's (`weapon_assaultriflemk2.png`), so their slots were empty: every Mk II, the Double Barrel and Sweeper shotguns, the Up-n-Atomizer, Unholy Hellbringer and Widowmaker, the Perico pistol, the Compact and smoke grenade launchers, the proximity mine, knuckle dusters, stone hatchet and hazardous jerry can. Copies under the HUD's names are in `scripts\Hud\Weapons`; the original files are unchanged. The Railgun (XM3) and the online Stun Gun use his Railgun and Stun Gun pictures.
- **No more Nitrous crash in Program Files.** While Windows won't let the HUD write to your game folder (Program Files, before you click Yes on the HUD's prompt), the nitrous script stopped with a red "Unhandled exception" message, and the mod shop could do the same: they couldn't make the HUD's save folder and gave up. They now carry on, and save once the folder can be written to.

### Changed

- **Lucia is no longer included.** Her model is someone else's paid work, and it was shared with this mod without their permission, which we didn't know, so her packages are gone from every release (2.2's and 2.5.0's HUD packages too, which had her built in). To play as Lucia, get her from her creator: [Lucia Caminos on Patreon](https://www.patreon.com/u10507693/posts/lucia-caminos-6-170646256) or [MP Jason & Lucia V](https://www.gta5-mods.com/player/mp-jason-lucia-v) on gta5-mods.com, or use another Lucia model. For Jason, get [Jason Duval](https://www.patreon.com/u10507693/posts/jason-duval-from-168652433) from the same creator, or [Jason Duval character from GTA VI](https://mod-hub.net/mod/personazh-jason-duval-z-gta-vi-dlya-gta-5/?lang=en) on mod-hub.net. The HUD's Lucia features (her character switching, wardrobe and portrait) stay in: her slot on the character wheel is off by default (`GTA6Hud.ini` `[Lucia] Enabled = False`) and turns on by itself once the game has loaded, when a Lucia ped named `lucia_s` (or the `[Lucia] Model` name) is in the game. The "not registered" message no longer names a Lucia package of ours.
- **One file to install: no more RegisterPatch.** The HUD package now does what `GTA-VI-Inspired-HUD-RegisterPatch` did: it switches the HUD's three packs on in `dlclist.xml` and raises the `gameconfig.xml` limits the HUD and Lucia need. It never lists a pack twice, and installing it again or over an older version no longer ends in "Installation FAILED" ("Unable to find XML Node"), the message the RegisterPatch gave everyone who updated. Lucia is still her own, optional package. With NaturalVision Enhanced, NVE's own `dlclist.xml` still needs the HUD's lines, as before.
- **Smoother frame times.** The HUD does the same with less work every frame:
  - **Controller button pictures no longer stall the game.** Every pad prompt, the weapon wheel, shops and pickups asked GTA6Hud which picture to show, and each time it polled all 16 joystick slots through Windows: up to a quarter of the time with a prompt on screen went there, in stalls of 25-35 ms. With `[Controller] Style = PlayStation` or `Xbox` it no longer polls at all; with `Auto`, every 2 seconds.
  - **No half-second freeze every 30 seconds when you drive somewhere new.** The minimap saved what it learned about the roads (a 31 MB file) on the game's thread; it's now written in the background. Its 3D buildings, road heights and water also fill in with about 1 ms a frame instead of up to 4.6, so new areas fill in a little more slowly.
  - **GTA6Hud:** the street name, the basketball hoop search and the personal-car badge look things up a few times a second instead of every frame, and NPC spin-outs watch cars within 100 m instead of 150.
  - **Our scripts:** fewer game calls each frame across the board: kill tracking reads each ped once in four frames outside a firefight, the honor and mod shop panels work their gradients out once, nitrous, witnesses, honor, the gym, police lights and stun guns scan less often or less, and the UI checks every script makes are answered once a frame. Skills and honor saves are written in the background. `ViExtras.ini` `[Honor] Debug` is now `False`.
- **The wanted box is GTA VI's.** "The cops are searching for you / and they have your description", with GTA VI's dark red star and the tells under it, rebuilt from a GTA VI frame: its size, the dark tint that fades towards the right, the faint top edge, the lighter, spaced-out lettering, and the darker red of the star and tell discs (the discs under the stars match). The other three messages ("A crime has been reported" and the rest) came from the FiveM version and aren't in GTA VI, so they're gone: the box shows while you're wanted and the police have at least one tell on you, for about seven seconds when a new one lights or your stars go up.
- **GTA VI's police lights.** The siren glow at the screen's edge is now GTA VI's, rebuilt frame by frame from the police chase in its trailer: a row of blue and red lights glowing up from the edge, one to four lit at a time, each flashing on its own beat. The brightest burn white in the middle, and where blue and red meet their light turns violet. They're biggest when the police are close (within 5 m) and shrink from 60 m out, so you can tell how near they are. **POLICE LIGHTS** in HUD OPTIONS (hold V) makes them smaller or bigger (60-140%). `ViExtras.ini` `[PoliceLights] Size`, `NearSize`, `FarSize`, `TallDistance`, `ShortDistance` and `RoundOpacity` set the same; `Shape = Wide` brings back the old flat lights.
- **GTA VI's police arrow.** When a police car with its siren on is coming, GTA VI's arrow points at it: a thin curved line on a ring round the middle of the screen, with a small point aimed at the car. It's white while the car is far, fills blue from the point as it closes in (all blue by 15 m) and goes once the police are beside you, the car or a cop on foot (inside 8 m). `ViExtras.ini` `[PoliceLights] Arrow`, `ArrowFull` and `ArrowGone` set it. GTA6Hud's police arrows stay off (`GTA6Hud.ini` `[PoliceArrow] Enabled = False`).

### Guides

- **Game in Program Files? Run the installer as administrator.** Both install guides (Step 6), the quick start and the README's update box say to right-click OpenIV or the OIV Package Installer â†’ Run as administrator when the game is under `C:\Program Files`, where an install without it can leave the old files in place.
- **AuraV-Lite with NaturalVision Enhanced.** The Enhanced guide has a section of its own for the two together, step by step: NVE and the HUD first, AuraV's files in the game folder (not `onigiri`), `AuraV\AuraV.ini` made before the first start with AuraV's start-up shortcuts off and its menu on F11, RenoDX's add-ons moved out, and Ray Tracing and DLSS on. The AuraV-Lite section is now for games without NVE.
- **Where the HUD's lines go in NVE's `dlclist.xml`.** The Enhanced guide and the README now say to add them just above the closing `</Paths>` at the bottom of the file, not under `<Paths>` at the top, where the game skips them.
- **Forests of San Andreas and GTA V Remastered.** Both install guides have a section for Larcius' tree and prop maps. On Legacy their OIVs go in after the HUD, and a troubleshooting row says which three pools to raise if the game then crashes while loading, instead of replacing the `gameconfig.xml` the HUD sets up. On Enhanced the guide covers NaturalVision Enhanced (packs in `onigiri`) and plain OpenRPF installs, and says not to mix them with Lively World Expansion.
- **Which Script Hook V .NET do you have?** The Enhanced guide's row for a game that closes by itself shows how to check (`ScriptHookVDotNet.asi` â†’ Properties â†’ Details says "Script Hook V .Net Enhanced") and to clear the old one's cache after swapping.
- **Central Real-Life Traffic and Environment.** The Enhanced guide has a section for CentralMods' NVE builds (tested with Traffic 2.9.1, Environment 0.2, NVE and Lively World Expansion). Their `dlclist.xml` replaces yours and leaves out the HUD's and Lucia's packs, so the guide says to add those lines back, to install ResourceExtensions for Traffic, and to keep Traffic's stock `gameconfig.xml`.

## 2.5.5 (20 October 2026)

### VI HUD 2.1

**GTA6Hud 2.1 is in**, with this mod's changes kept on top. What 2.1 brings:

- **Character switching like GTA V.** Michael, Franklin and Trevor swap exactly like the base game, and **Lucia is her own character in the world**, switched to with the same sky camera. The portraits lost their white background.
- **A new weapon wheel.** It just appears (no pop-in), with outlined text. Q (RB on a controller) changes tabs and E only uses. Gun pictures are sized by the gun, all snacks share one slot (and can be eaten in missions too), the fishing rod is gone, and the flashlight slot stays empty until you own one.
- **His VI pause menu is back** (CHALLENGES / COLLECTABLES), with new **ROBBER challenges**: rob tills, hold up stores, rob all 19 stores, steal cars and one of every vehicle type.
- **The kill cam never freezes you:** a slow-motion pan across the victim and you while you keep aiming, moving and turning. The crash camera got a "car crash cinematic" sound.
- **Clothes:** an OUTFITS rack with the full outfits the stores sell Michael, Franklin and Trevor. Hats and glasses only show what you own (Lucia's too).
- **Hats:** a hat or helmet knocked off anyone, you included, can be picked up and worn for a while. More people and nearly all guards wear hats.
- **New sounds** for notifications, picking up a weapon, "Crime reported", cash and the crash camera (`scripts\Hud\*.wav`).
- **Smaller fixes:** picking things up uses a full-body crouch, and the "+ item" lines sit on the right. GTA's own HUD pieces no longer come back in some parts of the map. Traffic cars no longer change colour in front of you, and the maker's emblem stays inside the vehicle card. Race and rental markers only show within 50 m. The HUD no longer stalls for 3-4 seconds after you spawn while police patrols wait for their models.

**Kept as in 2.5.4:** the 3D minimap (GTA6Hud 2.1's minimap isn't included), and the look of GTA's own pause screens and the character wheel (the restyled versions of those game screens aren't included). The VicePoint crosshair is built into 2.1 but switched off (`GTA6Hud.ini` `[Reticle] Enabled = False`), because this mod has its own crosshair.

### Added

- **The VI start screen on GTA V Legacy.** The landing page (STORY MODE / ONLINE) and the startup loading screen are the VI ones: a black screen, the GTA VI logo and a drifting Vice City picture strip. The GTA Online overlay has been removed from the Story Mode loading screen. GTA V Enhanced keeps its own start screen.
- **RegisterPatch 1.7, for the new `vihud` pack.** The 2.1 HUD art and movies come as a new pack, `vihud`, and `GTA-VI-Inspired-HUD-RegisterPatch-1.7.oiv` switches it on. Updating from 2.5.4 or older? Install the RegisterPatch once more. If it then says the install failed ("Unable to find XML Node"), that only means your older packs are registered already: it adds `vihud` first. NaturalVision Enhanced: copy `vihud` into `onigiri\dlcpacks` too and add `dlcpacks:/vihud/` to NVE's `dlclist.xml`.

### Fixed

- **Updating now really updates.** Up to 2.5.4, every file in the OIVs carried the same date, so Script Hook V .NET kept running the copy it had cached from your first install, and an update could look like it did nothing (HUD OPTIONS rows showing N/A, for example). The 2.5.5 files carry their real dates. If an earlier update still looks old, the install guides' troubleshooting has a row for clearing that cache.
- **The HUD no longer says Lucia is missing when she's installed.** GTA6Hud 2.1 checks for her `lucia_nophys` model, which this mod's Lucia pack doesn't have. It now checks for the model she actually uses.
- **The radio stays shut while you pick a character in a car.** Q / LB and E / RB step through the character wheel, but in a vehicle they are also the radio's keys, so picking someone opened the radio wheel or changed the station. The radio now waits until the character wheel is closed.
- **No more interaction dots in cutscenes.** GTA6Hud's small white dots on people, car doors, dropped weapons and shop items now stay hidden during cutscenes, character switches and any moment you don't have control, and only show within 2.5 m of you (they used to show from 5-6 m).
- **Switching to Lucia no longer traps you inside a building.** In GTA6Hud 2.1 she waits for you somewhere in the world, and her first spot was inside the building under Floyd's apartment in Vespucci, with no way out. If her spot is inside a building, she now waits on Vespucci Beach instead.
- **The fence keeps the cars it buys.** After you sell a car, it can't be sold again (you could get back in and sell the same car over and over), and it's gone once you walk away from it.
- **No more Vangelico marker.** The jewel store is closed for refurbishment in single player, so its robbery could never start. Its diamond is gone from the map (`Hud\Robbery\sites.txt`); the banks and stores are unchanged.

### Changed

- **The police no longer remember you.** GTA6Hud's police memory (cops recognising your face, outfit or car later and coming after you again) is off (`GTA6Hud.ini` `[Police] MemoryEnabled = False`), and its POLICE MEMORY switch is gone from HUD OPTIONS.
- **People report you less often.** Someone who saw an old crime no longer phones the police later when they spot you again (`ViExtras.ini` `[Memory] Gossip = False`), so no more stars out of nowhere. Witnesses now notice crimes from 25 m (was 35 m), recognise you half the time (was 70%), and take 12-20 seconds to make the call (was 9-15), so you have longer to stop them.
- **The OIV files say their version.** They're called `GTA-VI-Inspired-HUD-2.5.5-Legacy.oiv` and `GTA-VI-Inspired-HUD-2.5.5-Enhanced.oiv`, and the installer shows "GTA VI-Inspired HUD 2.5.5", so you can always tell which one you have. Handy when asking for help.

### Guides

- **Game in Program Files?** Both install guides have an "Updating by hand" section for when the installer can't write there, and a troubleshooting row for an update that still shows the old version.
- **The update box, the install guides and the NaturalVision Enhanced steps** name RegisterPatch 1.7 and the `vihud` pack.
- **The Enhanced guide names the right mod loader.** On GTA V Enhanced, Script Hook V's `xinput1_4.dll` is what loads `.asi` mods; `dinput8.dll` is the Legacy loader and Enhanced doesn't use it. Step 2 had them the other way round and called `xinput1_4.dll` optional.
- **Lively World Expansion with NaturalVision Enhanced.** The Enhanced guide has a section and a troubleshooting row for it. LWE's own `dlclist.xml` replaces NVE's and leaves out the HUD's packs, Lucia, three of NVE's newer packs and GTA's 2026 update, so the guide copies only LWE's packs and adds its lines to the list you already have.

## 2.5.4 (20 October 2026)

### Fixed

- **Your own music (On Demand) no longer freezes the game.** It played through GTA6Hud's player, which starts Windows' WPF media player inside GTA; on GTA V Legacy the game stopped responding as soon as it did. ViExtras now plays your music itself (Windows' Media Foundation decodes mp3, wav, wma and m4a, waveOut plays them) in the same order, with the same skipping and the same song and artist names, and it still remembers where each station was for half an hour.
- **Ammu-Nation works on GTA V Enhanced again** (no more black screen looping at the counter). GTA6Hud's gun shop read the weapon stats in a way only Legacy's script hook supports; it now reads them on both.
- **Surrendering (hold E near a cop) fills up and works every time.** The prompt shared GTA6Hud's single hold timer with its loot, shop and cash prompts, which it runs every frame for anything nearby, so the circle kept starting over at about 10%. The surrender now keeps its own timer, stays on the same cop while he can see you, and forgives the camera slipping off his head for a moment.
- **The star in the wanted box is sharp again.** The box is packed compressed, which broke the small red star up into blocks; the star is now a picture of its own, packed uncompressed and drawn over the box (`tools/wanted_star.py`).
- **On Demand no longer jumps straight back to the radio** after the radio was muted.
- **The radio wheel clears a leftover character-switch sound scene when you pick a station.** A switch can leave that scene running, and it keeps the car radio silent.

### Added

- **Four new switches in HUD OPTIONS** (hold V, or the camera button; the pause menu's HUD page has them too): **GREET / ANTAGONIZE**, **POLICE MEMORY**, **SPIN-OUTS** and **VI RADIO WHEEL**. Each one takes effect at once and is saved. Police memory off also makes the police forget you there and then. The VI radio wheel off gives you GTA's own radio wheel back.
- **Change the song from the radio wheel.** While your own music plays, **Left / Right** (the right stick on a controller) skip to the next or previous song; the mouse wheel (D-pad Right / Up) still steps between your music's stations.
- **Greet and antagonize work on a controller:** Y / Triangle greets (or defuses, or intimidates), B / Circle antagonizes. While the prompt is up, those buttons don't also get you into a car, reload or punch. X stays free for the HUD's shop and loot prompts. (`[Memory] PadGreet` / `PadAntagonize` in `ViExtras.ini`; they were off.)
- **On a controller, a right-stick click mutes the radio** while the wheel is open. D-pad Down did it before, and it's the character switcher's button too.
- **The logs say which build you have.** `ViExtras.log`, `ViCustoms.log` and `ViCrouch.log` start every session with a line like `==== ViExtras 2.5.4+202610201742.550baac on GTA V Enhanced 1.0.1158.16 ... ====`: the version, when it was built, and the game it runs on. Handy when asking for help.

### Changed

- **Smoother in traffic.** Every frame, the HUD's spin-out check read the driver and all four tyres of every car within 150 m, parked ones included: about 4 ms a frame in town. It now skips cars that are parked or slow (they can't spin out), and the HUD's whole share of a frame dropped from about 5-6 ms to about 2 ms. Spin-outs work as before.
- **Fewer police patrols closing in on you after a crime.** While the police remember your face, outfit or plate, GTA6Hud's Heat now sends 2 patrols at most, a minute apart, from 250-350 m away instead of 6 every 12 s from 90-160 m, and the police forget you twice as fast (`GTA6Hud.ini` `[Heat]` and `[Police]`). They still only recognise you when a cop can see you.
- **The Greet / Antagonize prompt is easy to switch off.** Set `Interact = False` under `[Memory]` in `scripts\ViExtras.ini`; the settings file and the README now say so. People still notice and remember you.

### Guides

- **A big "Updating? You only need one file" box** in the README and the release notes.
- **The Enhanced guide has a NaturalVision Enhanced section** (no OpenRPF; the HUD's packs go into `onigiri\dlcpacks`) and more on **AuraV-Lite**: move RenoDX's add-ons out (its menu crashes with them, and NVE comes with them), and move its menu key off F10, the HUD's settings-reload key.
- **AuraV-Lite with NVE: make `AuraV\AuraV.ini` before the first start**, with its three `[boot]` lines at `0`, so the game doesn't crash once first (the Enhanced guide's AuraV step 3).
- **A "Debug Assertion Failed!" box naming `renodx-dlssfix.addon64`** has a row in the Enhanced guide's troubleshooting table: that's RenoDX's DLSS fix add-on, not the HUD; without DLSS 5 you can delete it, and Visual C++ doesn't need reinstalling.

## 2.5.3 (20 October 2026)

### Fixed

- **Switching to Michael, Franklin and Trevor works again**, from the HUD's character wheel (hold Left Alt, or D-pad down) and with F5-F7. The wheel held GTA's switch input off, so the game ignored it. A new script, `ViSwitch.dll`, now runs the HUD's wheel: Michael, Franklin and Trevor switch with the game's own sky camera, and Lucia goes through the sky too, landing mid-scene at one of the characters' spots. It needs `[Lucia] Enabled = True` in `GTA6Hud.ini`, the default. With Lucia switched off, switch with GTA's own wheel (`[Swap] Enabled = False`).
- **Enhanced: no more crash right after switching to or from Lucia.** GTA6Hud's police code read the player's info in the middle of the swap; `ViSwitch` turns that one memory read off on Enhanced.

### Added

- **AuraV-Lite (path tracing) with the HUD** in the [Enhanced guide](INSTALL-ENHANCED.md): how to install it, and the one setting that keeps it from crashing with NaturalVision Enhanced.

## 2.5.2 (19 October 2026)

### Fixed

- **Enhanced: GTA6Hud's notifications show.** Messages like "Not enough money.", "Lose the cops first." and "Registered. It is yours now." never appeared on Enhanced, and `GTA6Hud.error.log` filled with a PostTicker error every 10 s: Script Hook V .NET Enhanced moved the type that call returns. ViExtras now posts them to the game's feed itself on Enhanced. Legacy is unchanged.
- **Leonida Customs always lets you go when it closes.** If putting the car back as paid for went wrong while closing, the car stayed frozen with the shop's camera on. Now the car, the camera and the HUD are let go whatever happens.
- **Leaving Leonida Customs with Esc or B held doesn't carry on into the game** (Esc's pause menu, B's cinematic camera): the key stays off until you let go of it.
- **D-pad Down in the radio wheel (mute, on a pad) no longer opens the character wheel**, the same fix the binoculars got: the character wheel stays shut while the radio wheel is open, and until you let go of D-pad Down.
- **On Demand goes quiet over the pause menu, cutscenes, black screens and death**, as GTA6Hud's own radio player does. Your music used to keep playing over the pause menu.
- **Leaving the car while your music plays gives the car its station back.** Its radio was left switched off, so getting back in was silent.
- **Throwing the switch to On Demand while the radio is muted unmutes it first**, as browsing stations does, so going back to the radio brings back the station you had (it came back as RADIO OFF).
- **A loading screen or a character switch pauses your music at once** and ends the radio wheel's slow motion there and then. If GTA6Hud's own radio takes over (`[Radio] Enabled = True`), it gets the car unmuted.
- **A nitrous kit changed in the shop works at once:** an upgrade gives the new bottle there and then. It used to need getting out of the car and back in.
- **Standing still with the weapon wheel, a menu or the phone open near a cop no longer counts as giving up** at 1-2 stars, and an arrest that didn't happen isn't tried again for 10 s.
- **The vehicle card can't go missing after Leonida Customs** with `[VehicleCard] RouteGauge = True`: the shop put GTA6Hud's card setting back to an old value when it closed.
- **RegisterPatch 1.6: installing it again sets the pool sizes.** OpenIV stops at the first pack that is already listed in `dlclist.xml` and calls the install failed, and that used to come before the pool sizes, so a second install (or one over an older patch) never set them. The pools come first now, and the guides say a "failed" second install just means it is already in.
- **Steadier scripts:** a one-off error no longer stops the police script for the session (with the stars held at 1), or leaves crouch ignoring its keys.

### Changed

- **`GTA6Hud.ini` `[MapIcons] Sprites` is the original list again.** 2.5.1 added LS Customs (72) to it, but that didn't make LS Customs show on the map from further away, so the change is undone.
- **Binoculars tell other scripts when D-pad down is theirs** (`Binoculars.HoldsCharacterKey`, like nitrous's), so a character wheel of another script stays shut while you zoom out.
- **Nitrous logs which input started each boost**, to track down reports of the wrong button boosting.
- `ViExtras.log` no longer says On Demand is disabled at every start; it says where your own music goes.

## 2.5.1 (19 October 2026)

### Changed

- **Police only shoot to kill when you're armed and wanted at 3+ stars.** The rest of the time every cop carries a stun gun, and you're arrested (BUSTED) instead: when a stun gun drops you, or when you stand still, unarmed, near a cop at 1-2 stars.
  - "Armed" is a gun in your hand, or one fired in the last 5 seconds.
  - The arrest is the game's own. You drop to 1 star (it only arrests at 1), GTA6Hud's police AI pauses, and the nearest cop on foot is told to arrest you. Draw a gun, or go 15 seconds without an arrest, and your stars come back.
  - **Surrender:** with stars, near a cop who can see you, look at him and hold **E** (X / Square on a pad) on the SURRENDER prompt. Your hands go up, you go down on your knees with your hands on your head, and you're arrested. Sprint to bolt (the stars come back). The pose uses the same Rockstar clips as the FiveM server's fenix-police.
  - GTA6Hud's own SURRENDER prompt never came up: its code returns before it can offer one. It's shown from here, through its prompt.
  - The weapons work with GTA6Hud's police AI: the weapon it re-arms each cop with is pointed at the stun gun, and back at the cop's own gun at 3+ stars when you're armed.
  - Settings: `[PoliceForce]` in `ViExtras.ini` (`LethalFromStars`, `ArmedGraceSeconds`, `ArrestWindowSeconds`, `Enabled`).
- **Binoculars are on the weapon wheel:** hold Tab (LB on a pad) and let go on the binoculars tile.
  - The tile is bottom right, or the next empty tile clockwise when a weapon sits there. It uses GTA6Hud's binoculars icon and opens the FiveM binoculars.
  - B no longer opens them. `[Binoculars] Key = B` brings the key back, and `WheelSlot = False` takes them off the wheel.
- **The radio wheel has a new look:** each station's logo fills its tile, the highlighted station is a little larger with a thin light outline, and the line and text are light grey.
  - Under the station name are the song playing and its artist, the game's own names for them. A talk station shows its genre instead.
  - Just after you change station the old song's name stays off for up to 3 seconds, until the new station's song is the one playing.
  - The song and artist are set in vi_radio's Anton from a glyph atlas in the HUD pack, so they show on Enhanced too (it can't draw pictures made while the game runs).
  - The open and close clicks are quieter (`[Radio] SoundVolume` 50 â†’ 20).
- **On Demand plays your own music.** In the radio wheel, press **Down** (arrow key) or push the **right stick down** to throw the switch to ON DEMAND, and **Up** to go back to the radio, the way the FiveM wheel does. The left icon's knob shows where it is.
  - Put `.mp3` / `.wav` / `.wma` / `.m4a` files in `scripts\Hud\Radio\CustomMusic`: they're the station MY MUSIC. A subfolder with tracks in it is a station of its own, named after the folder.
  - The song and artist show under the station name. GTA's next / previous track keys skip. It stops when you leave the car, and going back to the radio puts back the station you had on.
  - It plays through GTA6Hud's own custom music player. `[Radio] CustomMusicVolume` (0.20) sets how loud.
  - A station with no logo (yours, or one the game adds) gets a tile with its name on it, drawn live, so on Enhanced too.
- **Chase music takes over from the car radio:** while you're wanted and chase music plays (the game's wanted music, or GTA6Hud's `[Music]` tracks), the car radio goes quiet, and comes back when it ends. `[Radio] ChaseMusicTakesOver = False` lets them play together.
- **Minimap routes in the FiveM HUD's colours:** your own waypoint's route is teal (#47aba7) and a mission's or a race's is pink (#fc74a4), each with the FiveM HUD's lighter rim. They were the minimap's own light blue and a different pink. `[Minimap] RouteColours = False` in `ViExtras.ini` brings those back; it replaces `WaypointRoutePink`.
- **The turn-by-turn box matches the route:** the square behind the arrow is teal like your waypoint's route, not the original pink. The box follows your own waypoint, so it's always teal. The square is recoloured in GTA6Hud's own texture (`hud_gps_bg`, in the HUD pack's `vipause`; the rest of it is his, pixel for pixel), so it fades in and out cleanly.
- **Crash cam: the black bars top and bottom hold still.** They used to swell and shrink with the vignette's slow breathing, which looked like the frame pulsing. The vignette still breathes (`[CrashCam] OverlayPulse`).
- **GTA's own on-foot camera.** GTA6Hud's camera pulled in whenever you aimed or fired (LT / RT, right mouse) and held the walking camera at one distance, so V couldn't zoom out. It's off in `GTA6Hud.ini`; `[Camera] Enabled = True` brings it back.
- **Nitrous is on Left Shift** (X / Square on a pad). FiveM's Left Alt is also GTA's character wheel. `[Nitrous] KeyboardControl = 19` puts it back on Left Alt, and the wheel then stays shut while you drive a car with a bottle.
- **Smoother crawling:**
  - Holding W or S crawls continuously, one cycle running into the next. It used to start and stop on a timetable that didn't match the animation.
  - Letting go finishes the cycle before resting.
  - Turning eases in and out at 75Â° a second, at any frame rate, and pivots at the shoulders so the hips swing round. It used to be a degree a frame.
  - Holding A / D while lying still turns you on the spot the same way. It used to be a 10Â° step a second.
  - The blends are softer.
- **The legs crawl too.** On your front, each knee draws up along the ground as the opposite arm reaches, then pushes as that arm pulls. Rockstar's crawl dragged them. The hips roll and the waist bends with them.
  - These are our own clips, made from Rockstar's `move_crawl` (`vihud_crawl`, in the `vihudanims` pack). Arms, body and speed are Rockstar's.
  - `[Crawl] OwnClips = False` in `ViCrouch.ini` goes back to Rockstar's crawl, and so does a missing pack.
- **Crawling uses a body-sized collision capsule**, to keep the lying body out of slopes, steps and walls. `[Crawl] BodyCapsule = False` turns it off.
- **Lucia is a separate download:** `GTA-VI-Inspired-HUD-Lucia-Legacy.oiv` / `-Lucia-Enhanced.oiv`. Install it after the HUD and the RegisterPatch.
  - The HUD package is now the HUD alone, and much smaller.
  - Lucia's package adds her two packs to `dlclist.xml`, each only if it isn't listed yet.
  - The RegisterPatch (1.5) registers only the HUD's packs. Installs that already list Lucia's keep them.
  - Without Lucia installed, picking her on the character wheel shows GTA6Hud's notice that she isn't registered, and nothing else changes.

### Fixed

- **Nitrous: a look-alike circle** sat on the vehicle card whenever a waypoint was set, with or without a kit. It was GTA6Hud's route gauge, with nearly the same double-chevron icon. The card is now drawn the FiveM HUD's way on every vehicle: engine and fuel, plus the nitrous gauge only when the car has a kit. `[VehicleCard] RouteGauge = True` in `ViExtras.ini` gives cars without a kit GTA6Hud's own card back.
- **Nitrous fired on A as well as X on a controller.** On a keyboard it read the sprint control (Left Shift), which is also A on a pad, and a pad can read as a keyboard for a moment (a nudged mouse). The keyboard side now reads the Shift key itself; on a pad only X / Square boosts.
- **Leonida Customs could leave you stuck:** camera on the car, no controls, nothing answering (seen at the repair question). The menu ignores input until the keys held driving in come up, and an input that never read as up kept it ignoring you for good. It now waits 1.5 seconds at most, and holding Back (Backspace, Esc, B / Circle) for 2 seconds always leaves the shop. Its log notes what it asked and what you pressed.
- **The weapon wheel wouldn't open near dropped weapons.** GTA6Hud skips its wheel on any frame its "TAKE / SWAP" prompt for a weapon on the ground is up, and its carry limit drops your extra weapons right at your feet. So giving yourself weapons or picking one up left the wheel dead until you walked away. The prompt now steps aside while you hold the wheel button, and comes back when you let go (`[WeaponWheel] OverPickups` in `ViExtras.ini`).
- **Binoculars: D-pad down (zoom out) opened the character switcher.** GTA6Hud reads that button even while it's switched off, so its switcher is now held shut while the binoculars are up, and until you let go of the button.
- **BUSTED never happened with GTA6Hud.** It clears the wanted level the moment an arrest begins, and the game then drops the arrest (the cop walks back to his car). While one of our arrests is under way that's held off until the BUSTED screen shows, so the arrest completes.
- **Lucia: loading a save you quit as her could freeze the game**, while the HUD switched you back to her. GTA6Hud's automatic Lucia swap is switched off in `GTA6Hud.dll`: a 2-byte change in `UpdateLuciaMode`, the only change to that DLL. Lucia now only changes from the character wheel, and you load in as your story character.
- **Install guides:** a "Lucia is not registered" row (her two `dlclist.xml` lines are missing; the message's `VIHudSetup.exe` isn't part of this mod), and NVE's `dlclist.xml` lines listed one per line, so all four get copied.
- **WASTED / BUSTED only showed once per session.** Releasing the screen's text movie threw an error, which left the screen marked as still playing, so later deaths and arrests got the game's own screen.
- **WASTED in a vehicle:** the camera frames the vehicle from outside its body, follows it if it's still rolling, and comes back if the crash cam hands the view back at the same moment.

### Known issues

- **Switching to Michael, Franklin or Trevor doesn't work while the HUD's character wheel is on**, from the wheel or with F5-F7. The wheel holds GTA's character-switch input off every frame, and that also blocks the F keys. To switch, set `[Swap] Enabled = False` in `scripts\GTA6Hud.ini` and use GTA's own wheel (Lucia is then off the wheel). A fix is being tested.

## 2.5.0 (2026-10-19)

### Added: ported from the FiveM version

These live in new script files next to GTA6Hud's `GTA6Hud.dll`, which is left as it is: `ViExtras.dll`, `ViWasted.dll`, `ViCustoms.dll` and `ViCrouch.dll`.

- **WASTED / BUSTED screens.** Single player had none. From vi_wasted (GPL-3, see `src/ViWasted/LICENSE`).
- **Honor.**
  - Good and bad deeds raise and lower your honor.
  - A corner panel shows your mugshot and standing.
  - A +/- popup appears on the right edge, under "Crime reported".
  - The cracked "broken" state.
  - A layout editor moves the popup and panel, and saves where you put them. Set `[Honor] EditKey` in `ViExtras.ini` (Z, say) to open it.
- **Crosshair and kill marks.** A ring in vehicles, a 3-tick reticle on foot that spreads as you fire, and red, yellow or white kill marks.
- **Focus.**
  - Michael, Franklin and Trevor's special ability gets the FiveM look (vignette and frames).
  - Lucia gets FiveM's Focus itself.
- **Skills panel and gym.**
  - **K** opens the skills panel.
  - Push-ups and sit-ups on **N** / **Shift+N**.
  - A Health skill raises max health.
- **NPC memory (um_memory).**
  - People remember what you did to them, and witnesses report crimes.
  - Greet on **Y**, Antagonize on **U**.
- **Crash cam (FiveM design).** Roadside shots, a slow-motion hold, the vignette and bars, then back to your view. It hides the HUD, waypoint and vehicle card while it plays. GTA6Hud's own crash cam is still there, off by default.
- **Binoculars (FiveM design)**, on **B**. Smooth zoom, walking, night and thermal vision, and the FiveM lens, reticle and prompts. GTA6Hud's binoculars on the item wheel still work.
- **Radio wheel and stations** from the FiveM version. They replace GTA6Hud's radio carousel. On Demand is off, because it needs a FiveM server.
- **Nitrous** (StreetKings).
  - Hold **Left Alt** (X / Square on a pad) in a car with a bottle: boost, exhaust flames, screen effect.
  - Left Alt also opens GTA6Hud's character wheel, so the wheel stays shut while you drive a car with a bottle. Switch on foot, or use a controller, where nitrous is on X / Square.
  - The bottle refills from drifting, near misses and driving into oncoming traffic.
  - Its gauge sits in the vehicle card's gauge row, after engine and fuel. The row stays centered: while a car has nitrous, the card is drawn with GTA6Hud's own card code, with one more gauge.
  - A "Hold [key] to activate nitrous" tip shows when a bottle is fitted.
  - Bottles are bought per car at Leonida Customs (Street, Sport or Race NOS) and kept by plate (`[Nitrous] FittedBy` in `ViExtras.ini`).
- **Leonida Customs**, the FiveM version's mod shop, in place of GTA6Hud's LS Customs menu. It's its own `ViCustoms.dll`, GPL-3 like the FiveM resource (after renzu_customs by Renzuzu).
  - At the five Los Santos Customs: drive into the garage and stop, and it opens by itself.
  - The full-screen menu: Pro Builds, Cosmetics and Performance tabs, with categories, parts and paint.
  - Every option is previewed on the car and bought one at a time with your cash.
  - The vehicle card shows five stat bars with the factory tick, the green or red change, and road / off-road ratings.
  - The orbit camera has a view per category: drag or use the right stick to look round, scroll or use the triggers to zoom. **R** revs the engine.
  - Respray swatches by colour family, plus pearlescent, wheel colour, custom paint presets, neon and tire smoke.
  - Pro Builds fit a whole set of parts at once.
  - A repair prompt appears when the car is damaged.
  - Prices, labels and menus come straight from the FiveM config (`tools/gen_customs_data.py`). The text uses the shop's own fonts, rendered into glyph atlases.
  - Left out: the mechanic job (stock room, parts, spray cans), engine swaps, turbo kits, tire compounds and the custom colour picker.
  - GTA6Hud's shop still opens the garage doors and keeps GTA's own shop shut; only its menu is kept from opening.
- **Crouch and crawl**, its script ported from the FiveM server's emotes (um_emotes / rpemotes' crouch and crawl, by Mads). The animations are Rockstar's own, from GTA V. It's its own `ViCrouch.dll`, GPL-3.
  - **Left Ctrl crouches.** As on the server, it shares GTA's stealth key: tap once for stealth, again within a second to crouch.
  - **Right Ctrl lies down.** You dive if running. W / S crawl, A / D turn, Space rolls onto your back.
  - Keys are in `ViCrouch.ini`.
- **Wanted stars in the FiveM version's four states:**
  - white while the police can see you;
  - **flashing** when they've lost sight of you but are still chasing (new);
  - hollow when a crime was reported but nobody has seen you;
  - red once they're only searching.
  GTA6Hud's stars went red the moment no cop could see you.
- **Wanted box from the FiveM version** (vice_hud's #wanted). It says what the police are doing, with its star in the same state as the stars, and under it what they have on you that still fits: seen on camera, a gun (while they can see you, or fired in the last 12 s), the outfit you're wearing, your unmasked face (or you and another protagonist), the car you're in. It shows for about seven seconds when your stars or their state change. It replaces GTA6Hud's "cops are searching for you" box.
- **Directional police lights.** A siren nearby lights the screen edges facing it: red and blue lamps firing in bursts with a white pop, like a real lightbar. Only the nearest siren lights the screen, at the edge it's coming from (vice_hud's radius mode), with the lamps closer together than vice_hud's. Ambulances, fire trucks and lifeguard trucks don't count. They replace GTA6Hud's flat police arrows.

### Changed

- `GTA6Hud.ini` changes, so GTA6Hud's features don't double up with the ports:
  - `[Radio] Enabled = False`: the FiveM radio replaces it.
  - `[Hitmarkers] Enabled = False`: the kill marks replace it.
  - `[Interactions] NpcConversations = False`: NPC memory's Greet / Antagonize replace it.
- **Vehicle brand logos** are cropped to the card's title box, top and bottom, as on the FiveM HUD, and sharper (256 px). They no longer reach down into the gauge row.
- **Crash cam:** GTA6Hud's own crash cam no longer runs. The CRASH CAMERA toggle in the HUD's settings menu (hold V) now switches ours, and it's on by default (`[Cinematics] CrashCamera = True`).
- **Radio** opens on GTA's own radio wheel button (Q / D-pad Left, as bound in the game's settings), like GTA's radio, instead of a fixed Q key.
  - GTA's next / previous station keys still work on a keyboard.
  - The radio and its mute key don't react while a menu, the phone, the on-screen keyboard, or one of GTA6Hud's wheels or menus is open.
  - Nitrous also stands down while those are open.
- `[PoliceArrow] Enabled = False` in `GTA6Hud.ini`: the police lights replace it.
- `[Traffic] VarietyEnabled = False` in `GTA6Hud.ini`: see the traffic crash under Fixed. Passing cars keep the game's own looks.
- **3D minimap routes** keep the minimap's own colours: your waypoint cyan, a mission objective pink. `[Minimap] WaypointRoutePink = True` in `ViExtras.ini` swaps them: your waypoint pink, a mission vice_hud's teal.
- All 2.5 art is drawn from game texture dictionaries (`vix_*.ytd` in the vihudfonts pack), not from Script Hook V textures.

### Fixed

- **Legacy: stuck on a black screen after dying.** The game's respawn now takes over after the WASTED screen. Confirmed in game.
- **Enhanced: "texture creation failed" crashes** when 2.5 art loaded. Fixed by the texture dictionaries above.
- **Radio:** the radio showed twice, with the On Demand switch.
- **Radio didn't open:** a check for the on-screen keyboard read as "typing" all the time, which also blocked nitrous. It's removed. A blocked radio press is now logged with what had the keys.
- **Double vehicle card:** GTA6Hud's card could come back on (its settings reload switches it on) while the nitrous card was drawn too. Now only one is ever drawn.
- **Wanted box flickering:** in a close chase the game restarts its "lost sight" timer every frame or two. GTA6Hud's "cops are searching for you" box followed it and flashed. The FiveM version's wanted box (above) replaces it. It only comes up when your stars or their state change, so it can't flicker.
- **Enhanced: random crashes, as in 2.2.** On game build 1.0.1158.16, Script Hook V .NET Enhanced looks for the player's info at the wrong spot in memory. Every read of it can crash the game, and GTA6Hud's police features read it every frame. The 2.5 scripts switch that read off on Enhanced, so it returns a safe default for every script. They also leave the player alone during loading screens and character switches, and for 3 seconds after them or a script reload.
- **Enhanced: gym and NPC memory messages didn't show.** They used a notification call that Script Hook V .NET Enhanced doesn't have. They now post to GTA's own feed, on both versions.
- **Found in a review against the FiveM version, before release:**
  - **Leonida Customs:**
    - Lucia's cash works: she pays from her host character's money.
    - Cars without a mod kit are never sent a mod, which could crash the game.
    - Keys already held as the menu opens are ignored.
    - The screen always fades back in.
    - The camera keeps your view between screens.
    - A factory window tint is kept.
    - Small layout fixes against the shop's CSS.
  - **Minimap (`WaypointRoutePink = True`):** the swapped colours are vice_hud's pink (#fc74a4) for your waypoint and teal (#47aba7) for a mission, its destination disc included.
  - **Radio:** unmuting gives the muted car its radio back.
  - **Switches and loading screens:** the radio wheel's slow motion, Focus, the nitrous boost and crouch/crawl are all ended cleanly when one starts.
  - **Crouch / crawl:**
    - It belongs to the ped who took it.
    - Its keys only work with the game in front, and not while a menu, the phone or the binoculars are up.
    - A script reload no longer leaves weapon switching blocked.
  - **Saves:** skills XP, NPC memory and plate data are written safely. A save that can't be read is kept under a new name instead of being overwritten.
  - **Skills:** the driving skill's grip change is undone through the car model, even after the car is gone. Single player shares handling across every car of a model.
  - **NPC memory:**
    - Greet / Antagonize act once per key press.
    - In a car, only a hit counts as an attack.
  - **Nitrous:** the "Hold [key]" tip goes when you leave the car.
- **RegisterPatch 1.4 is safe to install again.** Each pack is only added to `dlclist.xml` when it isn't listed yet, so installing it twice, or over an older version, can't list a pack twice. Older versions added the lines every time.
- **Crash or freeze while driving.** GTA6Hud's traffic variety gives passing cars custom paint, wheels and maxed-out mods. Fitting those mods (SET_VEHICLE_MOD) crashes the game on some cars. It's switched off (`[Traffic] VarietyEnabled = False`).

- **Lucia (Legacy): lighter ped pack (v5).** 2.2's full-size Lucia could crash outdoors while the world streamed in.
  - Meshes are decimated and textures are Rockstar-sized (512, spec 256).
  - Only the head keeps its own skeleton, as on Rockstar's freemode peds.
  - Her default outfit is 18.4 MiB, down from ~110 MB.
  - Enhanced keeps 2.2's pack.
- **Lucia isn't lent to Franklin, Michael or Trevor near their mission markers any more** (`GTA6Hud.ini` `[Lucia] MissionRange = 0`). You become Lucia when you pick her on the character wheel.

### Removed

- The skills **level-up card** (FiveM's #skillup). It isn't part of GTA VI.

### Known issues

- **Switching to Michael or Trevor from the HUD's character wheel may not work, on Legacy and Enhanced.** The game ignores the wheel's simulated key press. A fix is being tested.
- **The minimap's waypoint route can look shaky.** A smoother route is being tested.
- **Greet / Antagonize** are keyboard only for now (Y / U).
- **Enhanced:** the random crashes have a fix (above), still being confirmed in play. If Enhanced crashes, send the logs listed in the install guide.
- **Lucia:** switching to her on Legacy can freeze the game. A fix is being tested.
- **Enhanced with NaturalVision Enhanced:** NVE's own `dlclist.xml` and `gameconfig.xml` take over from the RegisterPatch, so the HUD's packs don't load. Raising NVE's pools as well makes the game run out of memory while loading Story Mode. `INSTALL-ENHANCED.md` says what to add to NVE's `dlclist.xml` and to leave its `gameconfig.xml` alone.

## 2.2.0 (2026-10-18)

- **Minimap shows in fullscreen.** Added `ViMinimap.asi`, the plugin that draws it inside the game. It was missing from the 2.1 packages.
- **Lucia no longer crashes the game on load.** Register patch 1.3 raises `MetaDataStore` to 4000, plus the texture, model and expression pools, and registers her packs. Her ped pack was fixed for Legacy and Enhanced.
- **Commercial music removed.** Add your own tracks in `scripts\Hud\Music` and `scripts\Hud\Radio\CustomMusic`.
- Packaged as three OIVs (Legacy, Enhanced, RegisterPatch), built by `tools/build_oiv.py`.
- New README and beginner install guides for Legacy and Enhanced (Enhanced uses SHVDNE).

## Base

GTA6Hud 2.1's packages.
