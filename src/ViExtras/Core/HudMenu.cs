// HUD OPTIONS: every switch of the HUD in one menu (3.0, "everything toggleable").
using System;
using System.Collections.Generic;
using System.IO;
using ViExtras.NpcMemory;

namespace ViExtras
{

    public static class HudMenu
    {
        // POLICE LIGHTS: each press goes to the next size up, from the largest back to 0 (no lights)
        private static readonly int[] PoliceSizes = { 0, 60, 80, 100, 120, 140 };

        public static readonly string[] Pages = { "Hud", "Menus", "Map", "Phone", "Gameplay", "Keys", "Branding", "Packs" };

        private static string Gta6HudIni => Path.Combine(Paths.Scripts, "GTA6Hud.ini");
        private static string PacksIni => Path.Combine(Paths.Scripts, "ViPacks.ini");

        // [Switches] lines that are False when the file doesn't have them; the rest are True
        private static readonly HashSet<string> OffByDefault = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "WeaponFlash", "PoliceLights", "OldBountyPatrols", "ReplaceStoreHoldUps", "HeliLights" };

        private static readonly HashSet<string> G6OffByDefault = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Hud/Crosshair", "Needs/Enabled", "GunInfo/Enabled", "Hitmarkers/Enabled", "Robbery/ClerkFillsBag", "Waink/Enabled" };

        // GTA6Hud's new keys and the old key it reads when the new one isn't there (same table). The menu reads them
        // the same way and writes only the new key.
        private static readonly Dictionary<string, string> G6Alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Hud/StatusBars"] = "Settings/StatusBars",
            ["Hud/Crosshair"] = "Reticle/Enabled",
            ["Hud/Prompts"] = "Interact/Enabled",
            ["Hud/HelpBox"] = "HelpText/Enabled",
            ["Hud/Location"] = "Location/Enabled",
            ["Hud/VehicleCard"] = "VehicleCard/Enabled",
            ["Menus/PauseMenu"] = "PauseMenu/Enabled",
            ["Menus/Atm"] = "TopRight/AtmEnabled",
            ["Menus/InteractionMenuOnM"] = "SettingsMenu/ReplacesInteractionMenu",
            ["Menus/CharacterWheel"] = "Swap/Enabled",
            ["Menus/Customs"] = "Customs/Enabled",
        };

        /// <summary>A GTA6Hud key as GTA6Hud reads it: the new key, else its old alias, else its default.</summary>
        private static bool G6On(string sectionKey)
        {
            string v = Config.FileValue(Gta6HudIni, Sec(sectionKey), Key(sectionKey));
            if (v == null && G6Alias.TryGetValue(sectionKey, out string alias)) v = Config.FileValue(Gta6HudIni, Sec(alias), Key(alias));
            return v == null ? !G6OffByDefault.Contains(sectionKey) : IsTrue(v);
        }

        // GTA6Hud keys that need a restart (its list)
        private static readonly HashSet<string> G6Restart = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Menus/CharacterWheel", "Menus/Customs", "Dealership/Enabled" };

        private static List<string[]> _rows;

        /// <summary>Every row: { key, page, label, kind }.</summary>
        public static string[][] Rows()
        {
            if (_rows == null) _rows = Build();
            return _rows.ToArray();
        }

        private static List<string[]> Build()
        {
            var r = new List<string[]>();
            void Add(string page, string key, string label, string kind) => r.Add(new[] { key, page, label, kind });
            void Sw(string page, string name, string label) => Add(page, "SW:" + name, label, "restart");
            void G6(string page, string sectionKey, string label) => Add(page, "G6:" + sectionKey, label, G6Restart.Contains(sectionKey) ? "restart" : "gta6hud");

            // ---- Hud
            Add("Hud", "LOOK:Crosshair", "CROSSHAIR: VI / GTA V", "live");
            Add("Hud", "CROSSHAIR", "VI CROSSHAIR STYLE", "live");
            // Beta 6 (Gecko 12-05: "2.8.2 was perfect for crosshairs just go back to that"): 2.8.2's crosshair only. The VI
            // pistol reticle row went with 3.0's reticles, and GTA6Hud's VicePoint reticle row is gone: on with this one it
            // drew a second crosshair over it ("there is a duplicate crosshair").
            Add("Hud", "KILLMARKS", "KILL MARKS", "live");
            Add("Hud", "LOOK:WantedStars", "WANTED STARS: VI / GTA V", "live");
            Add("Hud", "STARS", "VI WANTED STARS STYLE", "live");
            Add("Hud", "WANTEDBOX", "WANTED BOX", "live");
            G6("Hud", "Hud/StatusBars", "STATUS BARS");
            Add("Hud", "INI:GTA6Hud.ini/TopLeft/ClearHelpText|True", "HIDE BARS DURING HELP", "restart");
            Add("Menus", "INI:GTA6Hud.ini/Menus/YieldToHelp|True", "LEAVE INTERACTION TO GTA DURING HELP", "restart");
            Add("Menus", "INI:GTA6Hud.ini/Menus/NativeShopContext|False", "USE GTA SHOP PROMPTS", "restart");
            Add("Menus", "INI:ViExtras.ini/Memory/TalkDuringSearch|True", "TALK WHILE POLICE SEARCH", "restart");
            G6("Hud", "Hud/Money", "MONEY");
            Add("Hud", "STOREMONEY", "MONEY IN STORES", "live");
            G6("Hud", "Hud/WeaponAmmo", "WEAPON AND AMMO");
            G6("Hud", "Hud/Prompts", "PROMPTS");
            G6("Hud", "Hud/HelpBox", "HELP BOX");
            G6("Hud", "Hud/Location", "LOCATION");
            G6("Hud", "Hud/VehicleCard", "VEHICLE CARD");
            G6("Hud", "Hud/Subtitles", "SUBTITLES");
            Sw("Hud", "ThreatRing", "THREAT RING");
            Sw("Hud", "OverheadMarkers", "OVERHEAD MARKERS");
            Sw("Hud", "WeaponFlash", "WEAPON FLASH");

            Add("Hud", "INI:ViExtras.ini/WantedStars/ClearedNotes|True", "NOTE WHEN THE STARS CLEAR", "restart");
            G6("Hud", "CashPopups/Enabled", "CASH POP-UPS");
            G6("Hud", "GunInfo/Enabled", "GUN INFO CARD");
            G6("Hud", "Hitmarkers/Enabled", "HITMARKERS");
            G6("Hud", "TopLeft/OxygenEnabled", "OXYGEN BAR");
            G6("Hud", "TopRight/BuckMeEnabled", "BUCKME BALANCE");
            G6("Hud", "VitalsGlow/Enabled", "LOW HEALTH GLOW");
            G6("Hud", "ScreenFx/KillFlash", "KILL FLASH");
            G6("Hud", "Sfx/NotificationSound", "NOTIFICATION SOUND");
            G6("Hud", "Sfx/WantedSound", "WANTED SOUND");
            // N41: the button pictures follow the pad in use (Auto); the shipped ini had PlayStation
            Add("Hud", "OPT:GTA6Hud.ini/Controller/Style|Auto|Auto,PlayStation,Xbox", "BUTTON PICTURES: AUTO / PLAYSTATION / XBOX", "gta6hud");

            // ---- Menus
            G6("Menus", "Menus/WeaponWheel", "WEAPON WHEEL");
            Add("Menus", "RADIO", "VI RADIO WHEEL", "live");
            Sw("Menus", "YourOwnMusic", "YOUR OWN MUSIC");
            Add("Menus", "LOOK:CharacterWheel", "CHARACTER WHEEL: VI / GTA V", "restart");
            Sw("Menus", "CharacterCards", "VI CHARACTER CARDS");
            Add("Menus", "INI:ViExtras.ini/Switcher/HideFeed|True", "CHARACTER CARDS HIDE THE NOTIFICATIONS", "restart");
            Add("Menus", "INI:ViExtras.ini/Switcher/SwitchKeyFollowsGame|True", "CHARACTER CARDS: GTA'S OWN SWITCH KEYS", "restart");
            Add("Menus", "INI:ViExtras.ini/Switcher/PadRbFirst|True", "CHARACTER CARDS: RB BEFORE D-PAD RIGHT", "restart");
            Add("Menus", "INI:ViExtras.ini/Switcher/PadVehicleRbSteps|True", "CHARACTER CARDS: IN A VEHICLE RB PICKS THE NEXT", "restart");   // beta 11
            G6("Menus", "QuickSwitch/Enabled", "QUICK SWITCH");
            G6("Menus", "Wheel/EquipmentTile", "WEAPON WHEEL: EQUIPMENT TILE");
            G6("Menus", "Wheel/ItemsTabEnabled", "WEAPON WHEEL: ITEMS TAB");
            G6("Menus", "Wheel/BlurEnabled", "WEAPON WHEEL: BLUR");
            G6("Menus", "Wheel/HidesMinimap", "WEAPON WHEEL HIDES THE MAP");
            Sw("Menus", "RadioWheel", "VI RADIO WHEEL");
            Add("Menus", "INI:ViExtras.ini/Radio/AllowOnFoot|False", "RADIO WHEEL ON FOOT", "restart");
            Add("Menus", "INI:ViExtras.ini/Radio/MuteInWheel|True", "RADIO QUIETER IN THE WHEEL", "restart");
            Add("Menus", "INI:ViExtras.ini/Radio/RadioSounds|True", "RADIO WHEEL SOUNDS", "restart");
            Add("Menus", "INI:ViExtras.ini/Radio/ChaseMusicTakesOver|True", "CHASE MUSIC TAKES OVER THE RADIO", "restart");
            Add("Menus", "INI:ViExtras.ini/Radio/CustomMusicShuffle|True", "YOUR OWN MUSIC: SHUFFLE", "restart");
            Add("Menus", "INI:ViExtras.ini/Radio/SteadyFastScroll|True", "RADIO: STATIONS DON'T JUMP SCROLLING FAST", "restart");   // N58
            G6("Menus", "Menus/PauseMenu", "PAUSE MENU");
            Add("Menus", "INI:GTA6Hud.ini/PauseMenu/AltTabGta|False", "ALT-TAB: GTA'S OWN PAUSE", "gta6hud");   // GTA6Hud step 90
            Add("Menus", "INI:GTA6Hud.ini/PauseMenu/PhonePause|True", "PAUSE WITH THE PHONE UP", "gta6hud");
            Add("Menus", "INI:GTA6Hud.ini/PauseMenu/StandAside|True", "PAUSE MENU STANDS ASIDE FOR GTA'S MENUS", "gta6hud");
            G6("Menus", "Menus/InteractionMenuOnM", "VI MENU ON M");
            G6("Menus", "Menus/Atm", "ATM");
            Add("Menus", "INI:GTA6Hud.ini/TopRight/AtmWalletLimit|True", "ATM: TAKE OUT WHAT THE WALLET HAS ROOM FOR", "gta6hud");   // N57, GTA6Hud step 107
            G6("Menus", "Menus/GunStore", "GUN STORE");
            G6("Menus", "Menus/Wardrobe", "WARDROBE");
            G6("Menus", "Menus/Customs", "CUSTOMS MENU");
            Add("Menus", "INI:ViCustoms.ini/Customs/Enabled", "LEONIDA CUSTOMS", "restart");
            Add("Menus", "INI:ViWasted.ini/Wasted/Enabled", "VI WASTED SCREEN", "restart");
            Add("Menus", "INI:ViWasted.ini/Busted/Enabled", "VI BUSTED SCREEN", "restart");

            // ---- Map
            Add("Map", "LOOK:Minimap", "MINIMAP: VI / GTA V", "info");
            // beta 11: ViMinimap's own on / off in scripts\MiniMap.settings (off: it gives GTA V's radar back and stops drawing)
            Add("Map", "MM:Enabled|1|0,1|b", "VI MINIMAP", "live");
            Add("Map", "COMPASS", "COMPASS STRIP", "live");
            Add("Map", "SW:DistrictTitle", "DISTRICT NAME ON ARRIVAL", "live");
            Sw("Map", "ShopIcons", "SHOP ICONS");
            Add("Map", "LOOK:Feed", "NOTIFICATIONS: VI / GTA V", "live");
            Sw("Map", "NotificationsBesideMap", "NOTIFICATIONS BOTTOM RIGHT");
            // GTA6Hud's minimap settings, only through its options hook (step 70; G6Hook): N/A without it
            Add("Map", "G6X:MiniMap/DayNight", "MAP DAY/NIGHT", "live");
            Add("Map", "G6X:MiniMap/OnlyInVehicle", "MAP IN VEHICLE ONLY", "live");
            Add("Map", "G6X:MiniMap/SearchCircle", "SEARCH CIRCLE", "live");
            // ViMinimap's own keys in scripts\MiniMap.settings (it reads them again every 2 s): the 2026-12-04 fixes
            Add("Map", "MM:MapOpacity|85|50,60,70,80,85,90,100|%", "MAP OPACITY BY DAY", "live");
            Add("Map", "MM:MapOpacityNight|50|40,50,60,70,85,100|%", "MAP OPACITY AT NIGHT", "live");
            Add("Map", "MM:PeekZoomOut|200|100,150,200,300|x", "MAP ZOOM-OUT ON A TAP OF Z / D-PAD DOWN", "live");
            Add("Map", "MM:IndoorZoom|200|100,150,200,300|x", "MAP ZOOM-IN INDOORS", "live");
            Add("Map", "MM:HeightIndoors|0|0,1|b", "MAP HEIGHT VIEW INDOORS", "live");
            Add("Map", "INI:ViExtras.ini/Minimap/FeedBesidePhone|True", "NOTIFICATIONS BESIDE THE PHONE", "restart");
            Add("Map", "INI:ViExtras.ini/Minimap/FeedFollowsEdge|True", "NOTIFICATIONS AT THE SCREEN'S EDGE", "restart");
            Add("Map", "INI:ViExtras.ini/Minimap/FeedFitsScreen|True", "NOTIFICATIONS FIT ANY SCREEN", "restart");
            Add("Map", "INI:ViExtras.ini/Minimap/RouteColours|True", "VI ROUTE COLOURS", "restart");
            Add("Map", "INI:ViExtras.ini/CompassStrip/Icons|True", "COMPASS ICONS", "restart");
            Add("Map", "INI:ViExtras.ini/CompassStrip/Distance|True", "COMPASS DISTANCES", "restart");
            G6("Map", "MapIcons/Enabled", "MAP ICONS");
            G6("Map", "ShopSigns/Enabled", "SHOP SIGNS");
            G6("Map", "Police/HideRadarBlips", "HIDE POLICE ON THE MAP");
            G6("Map", "Heists/MapBlips", "HEIST BLIPS");
            G6("Map", "Traffic/BlipTransit", "TRANSIT BLIPS");
            G6("Map", "Basketball/CourtBlips", "COURT BLIPS");
            Add("Map", "INI:ViExtras.ini/Gym/MapIcons|True", "GYM ICONS", "restart");
            // beta 11: PauseMap/Map3D is the pause map's high-detail tiles (the row was called "3D PAUSE MAP"); the 3D
            // pause map itself is PauseMap/Map3DLive (GTA6Hud reads it each time the map opens; off = ViMap3D never called)
            G6("Map", "PauseMap/Map3D", "PAUSE MAP: HIGH-DETAIL TILES");
            Add("Map", "INI:GTA6Hud.ini/PauseMap/Map3DLive|True", "3D PAUSE MAP", "gta6hud");
            Add("Map", "INI:GTA6Hud.ini/PauseMap/Map3DKeepSpeed|True", "3D PAUSE MAP: KEEP YOUR SPEED", "gta6hud");   // ViMap3D reads it each time the 3D map opens
            Add("Map", "INI:GTA6Hud.ini/PauseMap/BlipColours|True", "MAP BLIPS IN GTA'S COLOURS", "gta6hud");   // GTA6Hud step 92
            Add("Map", "INI:GTA6Hud.ini/PauseMap/LegendOtherBlips|True", "MAP LEGEND: OTHER PLACES ROW", "gta6hud");   // N54, GTA6Hud step 102
            G6("Map", "MapPictures/Enabled", "MAP PICTURES");
            G6("Map", "Search/ShowCircle", "POLICE SEARCH AREA ON THE MAP");
            G6("Map", "Map/WantedTintEnabled", "MAP TINT WHEN WANTED");
            G6("Map", "Map/ChaseFlash", "MAP FLASH IN A CHASE");

            // ---- Phone
            Add("Phone", "LOOK:Phone", "PHONE: VI / GTA V", "live");
            Sw("Phone", "PhoneWeather", "WEATHER ON THE PHONE");
            Sw("Phone", "PhoneWhiteBody", "WHITE PHONE");
            Sw("Phone", "Senders", "BOLD SENDER NAMES");
            Sw("Phone", "SideNotes", "SIDE NOTES");
            Sw("Phone", "BigPhone", "VI BIG PHONE");
            Add("Phone", "INI:ViExtras.ini/Phone/HideHud|True", "HIDE THE HUD WITH THE PHONE UP", "restart");
            Add("Phone", "INI:ViExtras.ini/Phone/Celsius|False", "WEATHER IN CELSIUS", "restart");
            // N2: off by default; only GTA V Enhanced reads it (Legacy always sends them)
            Add("Phone", "INI:ViExtras.ini/Phone/EnhancedScreenCalls|False", "PHONE WEATHER AND WHITE BODY ON ENHANCED", "restart");

            // ---- Gameplay: ViExtras
            Add("Gameplay", "GREET", "GREET / ANTAGONIZE", "live");
            Add("Gameplay", "CALMER", "CALMER POLICE", "live");
            Add("Gameplay", "POLICE", "POLICE LIGHTS SIZE", "live");
            Sw("Gameplay", "PoliceLights", "POLICE LIGHTS");
            Sw("Gameplay", "PoliceArrow", "POLICE ARROW");
            Sw("Gameplay", "HeliLights", "HELICOPTER LIGHTS");
            Add("Gameplay", "CAMWEIGHT", "CAMERA WEIGHT", "live");
            Sw("Gameplay", "CrashCamera", "CRASH CAMERA");
            Add("Gameplay", "BINOCULARS", "BINOCULARS", "live");
            Sw("Gameplay", "PoliceArrests", "POLICE ARRESTS");
            Sw("Gameplay", "StunGuns", "STUN GUNS");
            Add("Gameplay", "INI:ViExtras.ini/PoliceForce/SurrenderWhileGivingUp|True", "SURRENDER WHILE STANDING STILL", "restart");   // N12
            Add("Gameplay", "INI:ViExtras.ini/PoliceForce/SurrenderYieldsToPrompts|True", "SURRENDER STANDS ASIDE FOR OTHER PROMPTS", "restart");   // N55
            Add("Gameplay", "INI:ViExtras.ini/PoliceForce/OwnGunsForOthers|True", "STUN GUNS ONLY FOR YOU", "restart");   // police tased an NPC for ever
            Sw("Gameplay", "Witnesses", "WITNESSES");
            Sw("Gameplay", "IndoorCameras", "INDOOR CAMERAS");
            Sw("Gameplay", "OldBountyPatrols", "OLD BOUNTY PATROLS");
            Add("Gameplay", "INI:ViExtras.ini/BountyPatrols/DriverGetsBackIn|True", "PATROL DRIVERS GET BACK IN", "restart");   // N36
            Sw("Gameplay", "KeepYourGunInCars", "KEEP YOUR GUN IN CARS");
            Sw("Gameplay", "PeopleRemember", "PEOPLE REMEMBER");
            Sw("Gameplay", "PeopleTalk", "PEOPLE TALK");
            Sw("Gameplay", "YouTalk", "YOU TALK");
            Sw("Gameplay", "Honor", "HONOR");
            Sw("Gameplay", "PetDogs", "PET DOGS");
            Sw("Gameplay", "DogPoop", "DOG POOP");
            Add("Gameplay", "INI:ViExtras.ini/DogWalkers/QuietOnLspdfrDuty|True", "LSPDFR DUTY: NO DOG WALKER FIGHTS", "restart");   // N24
            Add("Gameplay", "INI:ViExtras.ini/Memory/NoFightsOnLspdfrDuty|True", "LSPDFR DUTY: NOBODY SQUARES UP", "restart");   // N24
            Add("Gameplay", "INI:ViExtras.ini/Memory/YieldToGta6HudConversations|True", "GREET / ANTAGONIZE GIVES WAY TO GTA6HUD'S STRANGER TALK", "restart");   // N28
            Add("Gameplay", "INI:ViExtras.ini/Memory/TurnedOnUsIsSelfDefence|True", "FIGHTING BACK IS SELF-DEFENCE", "restart");   // N49
            Sw("Gameplay", "Sit", "SIT");
            Sw("Gameplay", "Skills", "SKILLS");
            Sw("Gameplay", "Gym", "GYM");
            Sw("Gameplay", "Focus", "FOCUS");
            Sw("Gameplay", "Nitrous", "NITROUS");
            Sw("Gameplay", "FuelNozzle", "FUEL NOZZLE");
            Sw("Gameplay", "SlimJim", "SLIM JIM");
            Sw("Gameplay", "SlimJimWeapon", "SLIM JIM WEAPON");
            Sw("Gameplay", "Hotwire", "HOTWIRE");
            Sw("Gameplay", "ClonedKeySound", "CLONED KEY SOUND");
            Sw("Gameplay", "DiveShops", "DIVE SHOPS");
            Sw("Gameplay", "Vending", "VENDING");
            Sw("Gameplay", "Fridges", "FRIDGES");
            Sw("Gameplay", "VangelicoOpen", "VANGELICO OPEN");
            Sw("Gameplay", "Hostages", "HOSTAGES");
            Sw("Gameplay", "BankCustomers", "BANK CUSTOMERS");
            Sw("Gameplay", "ReplaceStoreHoldUps", "HUD REPLACES GTA STORE HOLD-UP");
            Sw("Gameplay", "Inventory", "INVENTORY");
            Add("Gameplay", "INI:ViCrouch.ini/Crouch/Enabled", "CROUCH", "restart");
            Add("Gameplay", "INI:ViCrouch.ini/Crouch/TapHold|False", "CROUCH: TAP TO CROUCH, HOLD FOR STEALTH", "restart");   // beta 11
            Add("Gameplay", "INI:ViCrouch.ini/Crawl/Enabled", "CRAWL", "restart");

            // ---- Gameplay: GTA6Hud (step 53 as installed, 2026-12-03; all True when absent)
            G6("Gameplay", "Gameplay/PoliceLoadouts", "POLICE LOADOUTS");
            G6("Gameplay", "Gameplay/BlockTalkButton", "BLOCK GTA V'S TALK BUTTON ON FOOT");
            G6("Gameplay", "Gameplay/LockedCarBreakIn", "BREAK-INS: CLONE / SLIM JIM / SMASH");
            G6("Gameplay", "Gameplay/Robbery", "ROBBERIES: MUGGINGS, HOLD-UPS, TILLS");
            G6("Gameplay", "Gameplay/CarjackStruggle", "CARJACK STRUGGLE");
            G6("Gameplay", "Gameplay/BodyLoot", "BODY LOOT");
            G6("Gameplay", "Gameplay/CrashShake", "CRASH SHAKE");
            G6("Gameplay", "Fence/SiteBlips", "FENCE SITE BLIPS");
            G6("Gameplay", "Lucia/AutoEnable", "LUCIA AUTO-ENABLE");
            G6("Gameplay", "Police/SmartAiEnabled", "SMART POLICE");
            G6("Gameplay", "Police/MemoryEnabled", "POLICE MEMORY");
            G6("Gameplay", "Heat/Enabled", "HEAT");
            G6("Gameplay", "Bounty/Enabled", "BOUNTY");
            G6("Gameplay", "Bounty/LesterEnabled", "LESTER");
            G6("Gameplay", "Wanted/SixStarEnabled", "SIX STARS");
            // GTA6Hud step 58: how long a cop has to look before they know your face (the white star, the face and
            // outfit tells); 0 = at once
            Add("Gameplay", "NUM:GTA6Hud.ini/Wanted/IdentifySeconds|5|0,2,3,5,8,10,15", "SECONDS BEFORE POLICE KNOW YOUR FACE", "gta6hud");
            G6("Gameplay", "Search/Enabled", "POLICE SEARCH");
            Add("Gameplay", "OPT:GTA6Hud.ini/Police/SearchTip|Feed|Feed,Box", "POLICE SEARCH TIP: FEED / BOX", "gta6hud");
            G6("Gameplay", "Police/Cctv", "CCTV CAMERAS");
            G6("Gameplay", "Wanted/SixStarTank", "SIX-STAR TANK");
            Add("Gameplay", "INI:GTA6Hud.ini/Search/NoBleedAtSixStars|True", "SIX STARS DON'T DROP IN A SEARCH", "gta6hud");   // N45, GTA6Hud step 101
            Add("Gameplay", "INI:GTA6Hud.ini/Interactions/NoThrowWithPhone|True", "NO THROWING WITH THE PHONE OUT", "gta6hud");   // N52, GTA6Hud step 104
            Add("Gameplay", "INI:GTA6Hud.ini/Races/GridOnStraight|True", "RACES: GRID ON THE FIRST STRAIGHT", "gta6hud");   // N13, GTA6Hud step 109
            Add("Gameplay", "INI:GTA6Hud.ini/Races/FillRouteGaps|True", "RACES: ROUTE TRAIL FOLLOWS THE ROADS", "gta6hud");   // N13, GTA6Hud step 110
            Add("Gameplay", "INI:ViExtras.ini/SetupCheck/Edition|True", "SETUP CHECK: WRONG EDITION'S PACKS", "restart");
            Add("Gameplay", "INI:ViExtras.ini/SetupCheck/Packs|True", "SETUP CHECK: HUD PACKS NOT LOADED", "restart");
            G6("Gameplay", "Robbery/ClerkFillsBag", "CLERK FILLS THE BAG");
            G6("Gameplay", "Waink/Enabled", "WAINK SCANNER");
            G6("Gameplay", "World/StreetCrime", "STREET CRIME");
            G6("Gameplay", "World/Speeders", "SPEEDERS");
            G6("Gameplay", "Driving/ManualStart", "MANUAL ENGINE START");
            G6("Gameplay", "Driving/NoFlip", "NO CAR FLIPPING");
            G6("Gameplay", "Driving/NoCrashFires", "NO CRASH FIRES");
            G6("Gameplay", "FuelStation/StallWhenEmpty", "STALL WHEN THE TANK IS EMPTY");
            G6("Gameplay", "Motion/Recoil", "RECOIL");
            Add("Gameplay", "INI:ViExtras.ini/Binoculars/WheelSlot|True", "BINOCULARS ON THE WEAPON WHEEL", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Binoculars/NightVision|True", "BINOCULARS: NIGHT VISION", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Binoculars/ThermalVision|True", "BINOCULARS: THERMAL", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Binoculars/AllowInVehicle|False", "BINOCULARS IN VEHICLES", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Focus/ScreenEffect|True", "FOCUS SCREEN EFFECT", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Nitrous/ScreenEffect|True", "NITROUS SCREEN EFFECT", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Nitrous/Flames|True", "NITROUS FLAMES", "restart");
            Add("Gameplay", "INI:ViExtras.ini/PoliceLights/RequireSiren|True", "POLICE LIGHTS ONLY WITH THE SIREN", "restart");
            Add("Gameplay", "INI:ViExtras.ini/PoliceLights/OnlyWhenWanted|True", "POLICE LIGHTS ONLY WHEN WANTED", "restart");
            Add("Gameplay", "INI:ViExtras.ini/CrashCam/DriverOnly|True", "CRASH CAMERA: DRIVING ONLY", "restart");
            Add("Gameplay", "INI:ViExtras.ini/CrashCam/SkipInMissions|True", "CRASH CAMERA: NOT IN MISSIONS", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Skills/ProgressNotes|True", "SKILL PROGRESS NOTES", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Skills/DrivingAffectsHandling|True", "DRIVING SKILL CHANGES HANDLING", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Honor/NotifyOnChange|False", "HONOR CHANGE NOTES", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Hostages/HumanShield|True", "HUMAN SHIELD", "restart");
            Add("Gameplay", "INI:ViExtras.ini/SlimJim/AlwaysHave|True", "SLIM JIM ALWAYS CARRIED", "restart");
            Add("Gameplay", "INI:ViExtras.ini/DogWalkers/MoreDogWalkers|True", "MORE DOG WALKERS", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/StashBag|True", "STASH BAG", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/TrunkTabs|True", "TRUNK TABS", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/ClothesBags|True", "CLOTHING BAGS COUNT AS BAGS", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/BagGoesWhenStashed|True", "EMPTY STASH BAG COMES OFF", "restart");   // N15
            Add("Gameplay", "INI:ViExtras.ini/Inventory/LootStaysWithCharacter|True", "ROBBERY LOOT STAYS WITH ITS CHARACTER", "restart");   // N26
            Add("Gameplay", "INI:ViExtras.ini/Inventory/Pickups|True", "PICK THINGS UP", "restart");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/FoodPickups|False", "PICK FOOD UP", "restart");
            Sw("Gameplay", "CameraWeight", "WEIGHTED CAMERA");
            Sw("Gameplay", "GreetAndAntagonize", "GREET AND ANTAGONIZE");
            Add("Gameplay", "INI:ViExtras.ini/Inventory/Enabled|True", "INVENTORY", "restart");
            G6("Gameplay", "World/Population", "MORE PEOPLE AROUND");
            G6("Gameplay", "World/Ambience", "WORLD AMBIENCE");
            G6("Gameplay", "World/Compounds", "GUARDED COMPOUNDS");
            G6("Gameplay", "Driving/Handling", "VI HANDLING");
            G6("Gameplay", "Driving/Impacts", "VI CRASH IMPACTS");
            G6("Gameplay", "Activities/BaseJump", "ACTIVITY: BASE JUMP");
            G6("Gameplay", "Activities/Scuba", "ACTIVITY: SCUBA");
            G6("Gameplay", "Activities/Watercraft", "ACTIVITY: WATERCRAFT");
            G6("Gameplay", "Outfit/Enabled", "OUTFITS");
            G6("Gameplay", "Interaction/Enabled", "INTERACTIONS");
            Add("Menus", "INI:ViWasted.ini/Wasted/RedFadeOut|True", "WASTED: RED FADE", "restart");
            Add("Menus", "INI:ViWasted.ini/Busted/BlackWhite|True", "BUSTED: BLACK AND WHITE", "restart");
            Add("Menus", "INI:ViWasted.ini/Busted/Skippable|True", "BUSTED: SKIPPABLE", "restart");
            Add("Menus", "INI:ViWasted.ini/Screen/LensDistortion|True", "WASTED / BUSTED: LENS DISTORTION", "restart");
            Add("Menus", "INI:ViWasted.ini/Screen/DepthOfField|True", "WASTED / BUSTED: DEPTH OF FIELD", "restart");
            Add("Menus", "INI:ViCustoms.ini/Customs/GarageDoors|True", "LEONIDA CUSTOMS: GARAGE DOORS", "restart");
            Add("Menus", "INI:ViCustoms.ini/Customs/ChameleonPaints|False", "LEONIDA CUSTOMS: CHAMELEON PAINTS", "restart");
            G6("Gameplay", "World/Enabled", "LIVING WORLD");
            G6("Gameplay", "World/RoadRage", "ROAD RAGE");
            G6("Gameplay", "World/PoliceChases", "POLICE CHASES");
            G6("Gameplay", "World/Muggings", "MUGGINGS");
            G6("Gameplay", "World/DriveBys", "DRIVE-BYS");
            G6("Gameplay", "Traffic/VarietyEnabled", "TRAFFIC VARIETY");
            G6("Gameplay", "Driving/Enabled", "DRIVING");
            G6("Gameplay", "Driving/SpinOuts", "SPIN-OUTS");
            G6("Gameplay", "FuelStation/Enabled", "FUEL STATIONS");
            G6("Gameplay", "FuelStation/BurnFuel", "BURN FUEL");
            G6("Gameplay", "Dealership/Enabled", "DEALERSHIP");
            G6("Gameplay", "Trunk/Enabled", "TRUNK");
            G6("Gameplay", "Heists/Enabled", "HEISTS");
            G6("Gameplay", "Needs/Enabled", "NEEDS");
            G6("Gameplay", "Consumables/Enabled", "CONSUMABLES");
            G6("Gameplay", "Fence/Enabled", "FENCE");
            G6("Gameplay", "Activities/Enabled", "ACTIVITIES");
            G6("Gameplay", "Basketball/Enabled", "BASKETBALL");
            G6("Gameplay", "Weather/Enabled", "WEATHER");
            G6("Gameplay", "DayLength/Enabled", "DAY LENGTH");
            G6("Gameplay", "RdrMovement/Enabled", "WEIGHTY MOVEMENT");
            G6("Gameplay", "FreeFire/Enabled", "FREE FIRE");
            G6("Gameplay", "Flinch/Enabled", "FLINCH");
            G6("Gameplay", "Cripple/Enabled", "CRIPPLE");
            G6("Gameplay", "Shoulder/Enabled", "SHOULDER SWAP");
            G6("Gameplay", "Motion/Enabled", "MOTION");
            G6("Gameplay", "Camera/Enabled", "CAMERA");
            G6("Gameplay", "TopLeft/StaminaEnabled", "STAMINA");
            G6("Gameplay", "Cinematics/KillCamera", "KILL CAMERA");
            G6("Gameplay", "Cinematics/CrashCamera", "CRASH CINEMATIC");
            G6("Gameplay", "WeaponsOnBack/Enabled", "WEAPONS ON BACK");
            G6("Gameplay", "WeaponsOnBack/EquipAnimations", "DRAW ANIMATIONS");
            G6("Gameplay", "Wheel/AllWeapons", "CARRY ALL WEAPONS");
            G6("Gameplay", "Music/Enabled", "MUSIC");
            G6("Gameplay", "Interactions/AmbientMelee", "AMBIENT MELEE");
            G6("Gameplay", "Interactions/MeleeThrow", "MELEE THROW");
            G6("Gameplay", "Interactions/NpcConversations", "NPC CONVERSATIONS");

            // ---- Keys: Enter on a row, then the new key (Esc / B cancels). "KEY:File/Section/Key|default"
            void K(string file, string sectionKey, string def, string label, string kind) =>
                Add("Keys", "KEY:" + file + "/" + sectionKey + "|" + def, label, kind);
            K("ViExtras.ini", "HudOptions/Key", "F9", "HUD OPTIONS", "live");
            K("ViExtras.ini", "HudOptions/PagePrev", "Q", "HUD OPTIONS: PAGE LEFT", "live");
            K("ViExtras.ini", "HudOptions/PageNext", "E", "HUD OPTIONS: PAGE RIGHT", "live");
            K("ViExtras.ini", "Keys/Interact", "E", "INTERACT", "live");
            K("ViExtras.ini", "Keys/ListUp", "Up", "LIST UP (BAG, TRUNK)", "live");
            K("ViExtras.ini", "Keys/ListDown", "Down", "LIST DOWN (BAG, TRUNK)", "live");
            K("ViExtras.ini", "Keys/ListAccept", "Return", "LIST USE (BAG, TRUNK)", "live");
            K("ViExtras.ini", "Keys/ListBack", "Back", "LIST CLOSE (BAG)", "live");
            K("ViExtras.ini", "Keys/TrunkSwap", "R", "TRUNK SECOND ACTION", "live");
            K("ViExtras.ini", "Keys/HotwireUp", "W", "HOTWIRE LEFT WIRE UP", "live");
            K("ViExtras.ini", "Keys/HotwireDown", "S", "HOTWIRE LEFT WIRE DOWN", "live");
            K("ViExtras.ini", "Keys/HotwireRightUp", "Up", "HOTWIRE RIGHT WIRE UP", "live");
            K("ViExtras.ini", "Keys/HotwireRightDown", "Down", "HOTWIRE RIGHT WIRE DOWN", "live");
            Add("Keys", "INI:ViExtras.ini/Keys/HotwireMouse", "HOTWIRE: MOUSE TURNS THE RIGHT WIRE", "live");
            K("ViExtras.ini", "Inventory/BagKey", "B", "STASH BAG", "restart");
            K("ViExtras.ini", "Skills/Key", "K", "SKILLS", "restart");
            K("ViExtras.ini", "Memory/GreetKey", "Y", "GREET", "restart");
            K("ViExtras.ini", "Memory/AntagonizeKey", "U", "ANTAGONIZE", "restart");
            K("ViExtras.ini", "Memory/StandingKey", "None", "STANDING WITH A PED", "restart");
            K("ViExtras.ini", "Gym/PushUpsKey", "N", "PUSH-UPS", "restart");
            K("ViExtras.ini", "Gym/SitUpsKey", "N, Shift", "SIT-UPS", "restart");
            K("ViExtras.ini", "Radio/Key", "None", "RADIO WHEEL", "restart");
            K("ViExtras.ini", "Radio/MuteKey", "O", "RADIO MUTE", "restart");
            K("ViExtras.ini", "Radio/ListKey", "X", "RADIO LIST", "restart");
            K("ViExtras.ini", "Binoculars/Key", "None", "BINOCULARS", "restart");
            K("ViExtras.ini", "Honor/EditKey", "None", "HONOR EDITOR", "restart");
            K("ViCrouch.ini", "Crouch/Key", "LControlKey", "CROUCH", "restart");
            K("ViCrouch.ini", "Crawl/Key", "RControlKey", "CRAWL", "restart");
            K("GTA6Hud.ini", "SettingsMenu/Key", "V", "HUD OPTIONS (HOLD)", "gta6hud");   // live from GTA6Hud step 55
            K("GTA6Hud.ini", "Bounty/LesterKey", "L", "CALL LESTER", "gta6hud");
            K("GTA6Hud.ini", "Activities/Key", "H", "ACTIVITIES", "gta6hud");   // [Activities] AltKey is read by nothing: no row
            K("GTA6Hud.ini", "Fence/TrackerKey", "T", "FENCE TRACKER", "gta6hud");
            K("GTA6Hud.ini", "Waink/ScanKey", "I", "WAINK SCAN", "gta6hud");
            K("GTA6Hud.ini", "Settings/ReloadKey", "F10", "RELOAD HUD SETTINGS", "gta6hud");
            // GTA6Hud step 53b: the slim jim's and the key cloner's rings (live since step 54)
            foreach (string tool in new[] { "SlimJim", "KeyCloner" })
            {
                string name = tool == "SlimJim" ? "SLIM JIM" : "KEY CLONER";
                K("GTA6Hud.ini", tool + "/TurnLeft", "A", name + ": TURN LEFT", "gta6hud");
                K("GTA6Hud.ini", tool + "/TurnRight", "D", name + ": TURN RIGHT", "gta6hud");
                K("GTA6Hud.ini", tool + "/Confirm", "W", name + ": CONFIRM", "gta6hud");
                K("GTA6Hud.ini", tool + "/Cancel", "Back", name + ": CANCEL", "gta6hud");
                Add("Keys", "G6:" + tool + "/MouseTurns", name + ": MOUSE TURNS", "gta6hud");
            }
            // GTA6Hud [KeyRemap] <key> = <key>: every GTA6Hud keyboard read and its prompt labels follow it
            foreach (string k in new[] { "E", "F", "G", "Q", "R", "T", "V", "X", "Z", "M" })
                K("GTA6Hud.ini", "KeyRemap/" + k, k, "GTA6HUD KEY " + k, "gta6hud");

            // ---- Branding
            Add("Branding", "LOOK:Branding", "BRANDING", "gta6hud");

            // ---- Packs: install-time, through ViSetup with the game closed
            Add("Packs", "PACK:HudMovie", "VI SKIN FOR GTA'S HUD MOVIE", "install");
            Add("Packs", "PACK:PauseMovies", "VI SKIN FOR GTA'S PAUSE MENU", "install");
            Add("Packs", "PACK:SwitchMovie", "VI SKIN FOR THE SWITCH MOVIE", "install");
            Add("Packs", "PACK:FeedMovie", "FEED MOVIE", "install");
            Add("Packs", "PACK:Frontend", "HUD LAYOUT (FRONTEND.XML)", "install");
            Add("Packs", "PACK:StartScreen", "START SCREEN", "install");
            Add("Packs", "PACK:PhoneMovies", "PHONE SCREENS", "install");
            Add("Packs", "INFO:ViSetup", "RUN VISETUP WITH THE GAME CLOSED", "info");
            Add("Packs", "INFO:Saves", "SAVES", "info");
            // the 3.0 settings layer (Core\Base.cs UserLayer)
            Add("Packs", "INFO:Settings", "SETTINGS", "info");
            Add("Packs", "RESET:All", "RESET ALL SETTINGS", "restart");
            return r;
        }

        private static string Upper(string camel)
        {
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < camel.Length; i++)
            {
                if (i > 0 && char.IsUpper(camel[i]) && !char.IsUpper(camel[i - 1])) b.Append(' ');
                b.Append(char.ToUpperInvariant(camel[i]));
            }
            return b.ToString();
        }

        /// <summary>Opens HUD OPTIONS (GTA6Hud's "All options" row calls this by reflection: the pad way in).</summary>
        public static void OpenOptions() => HudOptionsBridge.OpenRequested = true;

        // ---------------------------------------------------------------- values

        public static string Value(string key)
        {
            try
            {
                switch (key)
                {
                    case "GREET": return MemCfg.Interact ? "ON" : "OFF";
                    case "RADIO": return RadioWheel.On ? "ON" : "OFF";
                    case "POLICE": return (int)Math.Round(PoliceLights.SizeScale * 100f) + "%";
                    case "CROSSHAIR": return OnOff(Crosshair.On);
                    case "KILLMARKS": return OnOff(Crosshair.KillMarksOn);
                    case "STARS": return OnOff(WantedStars.On);
                    case "WANTEDBOX": return OnOff(WantedBox.On);
                    case "CAMWEIGHT": return OnOff(WeightedCam.On);
                    case "BINOCULARS": return OnOff(Binoculars.On);
                    case "CALMER": return OnOff(CalmerPolice.On);
                    case "STOREMONEY": return OnOff(StoreMoney.On);
                    case "COMPASS": return OnOff(CompassStrip.On);
                }
                int c = key.IndexOf(':');
                if (c < 0) return "N/A";
                string kind = key.Substring(0, c), rest = key.Substring(c + 1);
                switch (kind)
                {
                    case "SW": return OnOff(SwitchOn(rest));
                    case "LOOK": return LookValue(rest);
                    case "G6": return G6Hook.Get(rest) ?? OnOff(G6On(rest));   // the hook's keys from GTA6Hud itself
                    case "G6X": return G6Hook.Get(rest) ?? "N/A";
                    case "INI":
                    {
                        string[] p = IniParts(rest);
                        string v = Config.FileValue(Path.Combine(Paths.Scripts, p[0]), p[1], p[2]);
                        return OnOff(IsTrue(v ?? p[3]));
                    }
                    case "OPT":
                    {
                        string[] p = OptParts(rest);
                        string v = Config.FileValue(Path.Combine(Paths.Scripts, p[0]), p[1], p[2]);
                        return (string.IsNullOrWhiteSpace(v) ? p[3] : v.Trim()).ToUpperInvariant();
                    }
                    case "PACK": return PackIsGta(rest) ? "GTA V" : "VI";
                    case "INFO":
                        if (rest == "Saves") return Paths.SaveRootShown;
                        if (rest == "Settings") return UserLayer.AnyOn ? UserLayer.Shown : "IN THE INIS";
                        return "";
                    case "RESET": return !UserLayer.AnyOn ? "N/A" : ResetArmed ? "PRESS AGAIN" : "";
                    case "NUM":
                    {
                        float n = NumNow(NumParts(rest));
                        return n <= 0f ? "INSTANT" : n.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " S";
                    }
                    case "MM":
                    {
                        string[] p = MmParts(rest);
                        int n = MmNow(p);
                        if (p[3] == "b") return OnOff(n != 0);
                        if (p[3] == "x") return n <= 100 ? "OFF" : "X" + (n / 100f).ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
                        return n + "%";
                    }
                    case "KEY":
                    {
                        string[] p = KeyParts(rest);
                        string v = Config.FileValue(Path.Combine(Paths.Scripts, p[0]), p[1], p[2]);
                        if (string.IsNullOrWhiteSpace(v)) v = p[3];
                        return KeyBinds.TryParse(v, out System.Windows.Forms.Keys k) ? KeyBinds.Show(k) : v.Trim().ToUpperInvariant();
                    }
                }
            }
            catch { }
            return "N/A";
        }

        private static string OnOff(bool on) => on ? "ON" : "OFF";
        // "File/Section/Key|Default|a,b,c" -> { file, section, key, default, steps }
        private static string[] NumParts(string rest)
        {
            string[] bar = rest.Split('|');
            string[] p = bar[0].Split('/');
            return new[] { p[0], p[1], p[2], bar.Length > 1 ? bar[1] : "0", bar.Length > 2 ? bar[2] : "0" };
        }

        // the file's number, else the default (a value that isn't a number reads as the default too)
        private static float NumNow(string[] p)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string v = Config.FileValue(Path.Combine(Paths.Scripts, p[0]), p[1], p[2]);
            if (v != null && float.TryParse(v, System.Globalization.NumberStyles.Float, inv, out float f)) return f;
            return float.Parse(p[3], inv);
        }

        // "File/Section/Key|Default" -> { file, section, key, default (True when not given: a missing line is on) }
        private static string[] IniParts(string rest)
        {
            int bar = rest.IndexOf('|');
            string[] p = (bar >= 0 ? rest.Substring(0, bar) : rest).Split('/');
            return new[] { p[0], p[1], p[2], bar >= 0 ? rest.Substring(bar + 1) : "True" };
        }

        // "File/Section/Key|Default|A,B,C" -> { file, section, key, default, choices }
        private static long _resetArmedUntil;
        private static bool ResetArmed => _resetArmedUntil > 0 && RealTime.Ms < _resetArmedUntil;

        private static string[] OptParts(string rest)
        {
            string[] bar = rest.Split('|');
            string[] p = bar[0].Split('/');
            return new[] { p[0], p[1], p[2], bar.Length > 1 ? bar[1] : "", bar.Length > 2 ? bar[2] : "" };
        }

        // ---- MiniMap.settings: flat "Key=value" lines (no sections), ViMinimap's own file
        private static string MiniMapSettings => Path.Combine(Paths.Scripts, "MiniMap.settings");

        // "Key|Default|a,b,c|unit" -> { key, default, steps, unit (% / x / b) }
        private static string[] MmParts(string rest)
        {
            string[] bar = rest.Split('|');
            return new[] { bar[0], bar.Length > 1 ? bar[1] : "0", bar.Length > 2 ? bar[2] : "0", bar.Length > 3 ? bar[3] : "%" };
        }

        // the file's whole number for the key, else the default
        private static int MmNow(string[] p)
        {
            string v = MmRead(p[0]);
            return v != null && int.TryParse(v, out int n) ? n : int.Parse(p[1]);
        }

        private static string MmRead(string key)
        {
            string path = MiniMapSettings;
            if (!File.Exists(path)) return null;
            foreach (string line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.TrimStart().StartsWith(";")) continue;
                if (string.Equals(line.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) return line.Substring(eq + 1).Trim();
            }
            return null;
        }

        // the key's line set in place (the rest of the file byte for byte: encoding, line ends), or added at the end
        private static void MmWrite(string key, string value)
        {
            string path = MiniMapSettings;
            byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var enc = new System.Text.UTF8Encoding(bom);
            string text = enc.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            string[] lines = text.Split('\n');
            bool done = false;
            for (int i = 0; i < lines.Length && !done; i++)
            {
                string l = lines[i].TrimEnd('\r');
                int eq = l.IndexOf('=');
                if (eq <= 0 || l.TrimStart().StartsWith(";")) continue;
                if (!string.Equals(l.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                lines[i] = l.Substring(0, eq + 1) + value + (lines[i].EndsWith("\r") ? "\r" : "");
                done = true;
            }
            text = string.Join("\n", lines);
            if (!done) text += (text.Length == 0 || text.EndsWith("\n") ? "" : nl) + key + "=" + value + nl;
            File.WriteAllBytes(path, Concat(enc.GetPreamble(), enc.GetBytes(text)));
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            byte[] r = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, r, 0, a.Length);
            Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
            return r;
        }

        private static bool IsTrue(string v) => v != null && (v.Equals("True", StringComparison.OrdinalIgnoreCase) || v == "1" || v.Equals("On", StringComparison.OrdinalIgnoreCase));
        private static string Sec(string sk) => sk.Substring(0, sk.IndexOf('/'));
        private static string Key(string sk) => sk.Substring(sk.IndexOf('/') + 1);

        private static bool SwitchOn(string name)
        {
            string v = Config.FileValue(Paths.Ini, Config.Switches, name);
            return v == null ? !OffByDefault.Contains(name) : IsTrue(v);
        }

        private static bool PackIsGta(string name) =>
            string.Equals(Config.FileValue(PacksIni, "Packs", name), "GTA", StringComparison.OrdinalIgnoreCase);

        private static string LookValue(string piece)
        {
            if (piece == "Minimap") return "VI (GTA V RADAR: LATER)";
            if (piece == "Branding")
            {
                string v = Config.FileValue(Gta6HudIni, "Branding", "Style");
                return string.Equals(v, "V", StringComparison.OrdinalIgnoreCase) ? "GTA V" : "VI";
            }
            return Config.LookIsGta(piece) ? "GTA V" : "VI";
        }

        public static string Note(string key)
        {
            if (key == "LOOK:Phone" && Config.LookIsGta("Phone")) return "THE PHONE'S SCREENS: PACKS";
            if (key == "LOOK:Feed" && Config.LookIsGta("Feed") && !PackIsGta("FeedMovie")) return "NEEDS THE NEW FEED MOVIE";
            if (key == "LOOK:Minimap") return "FOLLOW-UP: VIMINIMAP";
            if (key.StartsWith("PACK:")) return "NEEDS INSTALL: VISETUP";
            if (key.StartsWith("G6X:") && !G6Hook.Present) return "NEEDS GTA6HUD'S OPTIONS HOOK (STEP 70)";
            if (key.StartsWith("NUM:GTA6Hud.ini/Wanted/IdentifySeconds|")) return "HOW LONG A COP MUST SEE YOU; THE PLATE AND CAMERAS STILL COUNT AT ONCE";
            if (key.StartsWith("MM:Enabled|")) return "OFF: GTA V'S RADAR";
            if (key.StartsWith("INI:GTA6Hud.ini/PauseMap/Map3DLive|")) return "OFF: THE FLAT PAUSE MAP";
            if (key.StartsWith("MM:MapOpacity|")) return "85: SOLID AS IN 2.8.2; 50: SEE-THROUGH AS IN GTA VI";
            if (key.StartsWith("MM:PeekZoomOut|")) return "A SHORT TAP; HOLDING STAYS THE HUD PEEK";
            if (key.StartsWith("MM:IndoorZoom|")) return "ON FOOT, IN ROOMS WITHOUT A FLOOR PLAN";
            if (key.StartsWith("MM:HeightIndoors|")) return "OFF: NO ROOFTOP ZOOM-OUT ON UPPER FLOORS";
            if (key == "INFO:Settings") return UserLayer.AnyOn ? "THE SETTINGS YOU CHANGED; UPDATES KEEP THEM" : "THIS PACKAGE KEEPS THE SETTINGS IN THE INIS ONLY";
            if (key == "RESET:All") return !UserLayer.AnyOn ? "NEEDS THE 3.0 PACKAGE'S DEFAULTS (HUD\\DEFAULTS)"
                : (ResetArmed ? "PRESS AGAIN: " : "") + "EVERY HUD SETTING GOES BACK TO THIS RELEASE'S DEFAULTS";
            if (key == "INFO:Saves") return Paths.SaveRoot == null ? "PROGRESS STAYS IN THE GAME FOLDER" : "YOUR PROGRESS; COPIED FROM THE GAME FOLDER ONCE";
            if (key.StartsWith("KEY:ViExtras.ini/Keys/Interact|")) return "SIT, DOGS, BAG AND TRUNK LISTS (GTA6HUD'S PROMPTS: GTA6HUD KEY E)";
            if (key.StartsWith("KEY:GTA6Hud.ini/KeyRemap/")) return "GTA6HUD'S PROMPTS FOR THIS KEY USE THE ONE SHOWN";
            if (IsKeyRow(key)) return "ENTER, THEN PRESS THE NEW KEY";
            return null;
        }

        // ---------------------------------------------------------------- changes

        // A switch flipped from the menu: on its [Switches] line in ViExtras.ini, and in the log. Turning a piece's
        // switch on while its [Looks] says GTA hands the piece back to its switches ([Looks] = VI).
        private static bool Flip(bool now, string section, string key, string what)
        {
            bool on = !now;
            Config.SetLine(section, key, on ? "True" : "False");
            Log.Write("HudMenu", what + " " + (on ? "on" : "off") + " (HUD OPTIONS)");
            string piece = Config.LookOf(section, key);
            if (on && Config.LookIsGta(piece)) SetLook(piece, false);
            return on && !Config.LookIsGta(piece);
        }

        public static void Toggle(string key)
        {
            try { ToggleCore(key); KeyBinds.Reload(); }
            catch (Exception ex) { Log.Write("HudMenu", key + ": " + ex.Message); }
            HudOptionsApi.Changed();
        }

        /// <summary>A KEYS row: Enter asks for a key (HUD OPTIONS) instead of switching.</summary>
        public static bool IsKeyRow(string key) => key != null && key.StartsWith("KEY:");

        // "File/Section/Key|Default" -> { file, section, key, default }
        private static string[] KeyParts(string rest)
        {
            int bar = rest.IndexOf('|');
            string def = bar >= 0 ? rest.Substring(bar + 1) : "None";
            string[] p = (bar >= 0 ? rest.Substring(0, bar) : rest).Split('/');
            return new[] { p[0], p[1], p[2], def };
        }

        /// <summary>
        /// A KEYS row's new key ("E", "N, Shift", "None": the Keys name) on its line in its file; ViExtras' keys take at
        /// once (KeyBinds.Reload, and HUD OPTIONS reads its own key on each press).
        /// </summary>
        public static void SetKey(string key, string keyName)
        {
            try
            {
                if (!IsKeyRow(key)) return;
                string[] p = KeyParts(key.Substring(4));
                // GTA6Hud reads one key per line: no modifiers there
                if (p[0].Equals("GTA6Hud.ini", StringComparison.OrdinalIgnoreCase)
                    && KeyBinds.TryParse(keyName, out System.Windows.Forms.Keys g)) keyName = (g & System.Windows.Forms.Keys.KeyCode).ToString();
                Config.SetFileLine(Path.Combine(Paths.Scripts, p[0]), p[1], p[2], keyName);
                HudOptionsApi.Changed();
                KeyBinds.Reload();
                Log.Write("HudMenu", p[0] + " " + p[1] + "/" + p[2] + " = " + keyName + " (HUD OPTIONS)");
            }
            catch (Exception ex) { Log.Write("HudMenu", key + ": " + ex.Message); }
        }

        private static void ToggleCore(string key)
        {
            switch (key)
            {
                case "CROSSHAIR": Crosshair.On = Flip(Crosshair.On, "Crosshair", "Enabled", "crosshair"); return;
                case "KILLMARKS": Crosshair.KillMarksOn = Flip(Crosshair.KillMarksOn, "Crosshair", "KillMarks", "kill marks"); return;
                case "STARS": WantedStars.On = Flip(WantedStars.On, "WantedStars", "Enabled", "VI wanted stars"); return;
                case "WANTEDBOX": WantedBox.On = Flip(WantedBox.On, "WantedBox", "Enabled", "wanted box"); return;
                case "CAMWEIGHT": WeightedCam.On = Flip(WeightedCam.On, "WeightedCam", "Enabled", "camera weight"); return;
                case "BINOCULARS": Binoculars.On = Flip(Binoculars.On, "Binoculars", "Enabled", "binoculars"); return;
                case "CALMER": CalmerPolice.On = Flip(CalmerPolice.On, Config.Switches, "CalmerPolice", "calmer police"); return;
                case "STOREMONEY": StoreMoney.On = Flip(StoreMoney.On, Config.Switches, "MoneyInStores", "money in stores"); return;
                case "COMPASS": CompassStrip.On = Flip(CompassStrip.On, "CompassStrip", "Enabled", "compass strip"); return;
                case "GREET":
                    MemCfg.Interact = !MemCfg.Interact;
                    if (!MemCfg.Interact) Interact.Hide();
                    Config.SetLine("Memory", "Interact", MemCfg.Interact ? "True" : "False");
                    Log.Write("Memory", "Greet / Antagonize " + (MemCfg.Interact ? "on" : "off") + " (HUD OPTIONS)");
                    return;
                case "RADIO":
                    bool on = Flip(RadioWheel.On, "Radio", "Enabled", "VI radio wheel");
                    RadioWheel.Switch(on);
                    return;
                case "POLICE":
                    int now = (int)Math.Round(PoliceLights.SizeScale * 100f), next = PoliceSizes[0];
                    foreach (int s in PoliceSizes) if (s > now) { next = s; break; }
                    PoliceLights.SizeScale = next / 100f;
                    Config.SetLine("PoliceLights", "Size", next.ToString());
                    Log.Write("PoliceLights", "size " + next + "% (HUD OPTIONS)");
                    return;
            }
            int c = key.IndexOf(':');
            if (c < 0) return;
            string kind = key.Substring(0, c), rest = key.Substring(c + 1);
            switch (kind)
            {
                case "SW":
                {
                    bool v = !SwitchOn(rest);
                    Config.SetFileLine(Paths.Ini, Config.Switches, rest, v ? "True" : "False");
                    Log.Write("HudMenu", rest + " " + (v ? "on" : "off") + " after a restart (HUD OPTIONS)");
                    return;
                }
                case "LOOK":
                    if (rest == "Minimap") return;   // GTA V's radar at runtime is the ViMinimap follow-up
                    if (rest == "Branding")
                    {
                        bool toV = LookValue("Branding") == "VI";
                        Config.SetFileLine(Gta6HudIni, "Branding", "Style", toV ? "V" : "VI");
                        Config.SetFileLine(Paths.Ini, Config.Looks, "Branding", toV ? "V" : "VI");
                        Log.Write("HudMenu", "branding " + (toV ? "GTA V" : "VI") + " (HUD OPTIONS)");
                        return;
                    }
                    SetLook(rest, !Config.LookIsGta(rest));
                    return;
                case "G6X":
                case "G6":
                {
                    // GTA6Hud applies the hook's keys itself (side effects and the save); without it the old file write
                    string now = G6Hook.Get(rest);
                    if (now != null)
                    {
                        bool on = now != "ON";
                        bool done = G6Hook.Set(rest, on);
                        Log.Write("HudMenu", "GTA6Hud " + rest + " " + (on ? "on" : "off") + " through its hook" + (done ? "" : " (it said no)") + " (HUD OPTIONS)");
                        return;
                    }
                    if (kind == "G6X") { Log.Write("HudMenu", "GTA6Hud " + rest + ": needs GTA6Hud's options hook (step 70)"); return; }
                    bool was = G6On(rest);
                    Config.SetFileLine(Gta6HudIni, Sec(rest), Key(rest), was ? "False" : "True");
                    Log.Write("HudMenu", "GTA6Hud " + rest + " " + (was ? "off" : "on") + " (HUD OPTIONS)");
                    return;
                }
                case "OPT":
                {
                    // the next of the choices after what the file says (case ignored), round to the first
                    string[] p = OptParts(rest);
                    string file = Path.Combine(Paths.Scripts, p[0]);
                    string v = Config.FileValue(file, p[1], p[2]);
                    string now = string.IsNullOrWhiteSpace(v) ? p[3] : v.Trim();
                    string[] choices = p[4].Split(',');
                    int at = Array.FindIndex(choices, x => string.Equals(x, now, StringComparison.OrdinalIgnoreCase));
                    string next = choices[(at + 1) % choices.Length];
                    Config.SetFileLine(file, p[1], p[2], next);
                    Log.Write("HudMenu", p[0] + " " + p[1] + "/" + p[2] + " = " + next + " (HUD OPTIONS)");
                    return;
                }
                case "INI":
                {
                    string[] p = IniParts(rest);
                    string file = Path.Combine(Paths.Scripts, p[0]);
                    string v = Config.FileValue(file, p[1], p[2]);
                    bool was = IsTrue(v ?? p[3]);
                    Config.SetFileLine(file, p[1], p[2], was ? "False" : "True");
                    Log.Write("HudMenu", p[0] + " " + p[1] + "/" + p[2] + " " + (was ? "off" : "on") + " after a restart (HUD OPTIONS)");
                    return;
                }
                case "NUM":
                {
                    // the next step up from what the file says, round to the first
                    string[] p = NumParts(rest);
                    float now = NumNow(p);
                    string[] steps = p[4].Split(',');
                    string next = steps[0];
                    foreach (string st in steps)
                        if (float.Parse(st, System.Globalization.CultureInfo.InvariantCulture) > now + 0.001f) { next = st; break; }
                    Config.SetFileLine(Path.Combine(Paths.Scripts, p[0]), p[1], p[2], next);
                    Log.Write("HudMenu", p[0] + " " + p[1] + "/" + p[2] + " = " + next + " (HUD OPTIONS)");
                    return;
                }
                case "MM":
                {
                    // the next step up from what the file says, round to the first; ViMinimap takes it within 2 s
                    string[] p = MmParts(rest);
                    int now = MmNow(p);
                    string[] steps = p[2].Split(',');
                    string next = steps[0];
                    foreach (string st in steps)
                        if (int.Parse(st) > now) { next = st; break; }
                    MmWrite(p[0], next);
                    Log.Write("HudMenu", "MiniMap.settings " + p[0] + " = " + next + " (HUD OPTIONS)");
                    return;
                }
                case "RESET":
                {
                    // the confirm: a first press arms it for 5 s, a second one resets
                    if (!UserLayer.AnyOn) return;
                    if (!ResetArmed) { _resetArmedUntil = RealTime.Ms + 5000; return; }
                    _resetArmedUntil = 0;
                    int n = UserLayer.ResetAll();
                    Log.Write("HudMenu", "RESET ALL SETTINGS: " + n + " ini(s) back to this release's defaults (HUD OPTIONS)");
                    // beta 11 (reported as "does nothing"): say that it happened, and that GTA6Hud's own half needs F10 / a restart
                    try { Feed.Post(n > 0 ? "VI HUD: settings reset to this release's defaults (" + n + " files). Press F10 or restart the game for all of it to show."
                                                         : "VI HUD: nothing was reset. See ViExtras.log."); } catch { }
                    return;
                }
                case "PACK":
                {
                    bool toGta = !PackIsGta(rest);
                    Config.SetFileLine(PacksIni, "Packs", rest, toGta ? "GTA" : "VI");
                    Log.Write("HudMenu", "pack " + rest + " wanted " + (toGta ? "GTA" : "VI") + "; ViSetup does it with the game closed");
                    return;
                }
            }
        }

        /// <summary>
        /// [Looks] piece = GTA (GTA V's own piece) or VI, written to ViExtras.ini, the GTA6Hud half of the piece to
        /// GTA6Hud.ini, and the ViExtras half put in place at once.
        /// </summary>
        public static void SetLook(string piece, bool gta)
        {
            if (piece == null) return;
            Config.SetFileLine(Paths.Ini, Config.Looks, piece, gta ? "GTA" : "VI");
            switch (piece)
            {
                case "Crosshair":
                    // GTA V's reticle needs GTA6Hud's off too; VI leaves GTA6Hud's own reticle row as the player set it
                    if (gta) Config.SetFileLine(Gta6HudIni, "Hud", "Crosshair", "False");
                    break;
                case "WantedStars": Config.SetFileLine(Gta6HudIni, "Hud", "WantedStars", gta ? "False" : "True"); break;
                case "CharacterWheel": Config.SetFileLine(Gta6HudIni, "Menus", "CharacterWheel", gta ? "False" : "True"); break;
            }
            ApplyLooks();
            HudOptionsApi.Changed();
            Log.Write("HudMenu", piece + " look " + (gta ? "GTA V" : "VI") + " (HUD OPTIONS)");
        }

        /// <summary>The live switches again from the file, [Looks] included (Config.Get applies it).</summary>
        internal static void ApplyLooks()
        {
            Crosshair.On = Config.Get("Crosshair", "Enabled", true);
            Crosshair.KillMarksOn = Config.Get("Crosshair", "KillMarks", true);
            WantedStars.On = Config.Get("WantedStars", "Enabled", true);
            WantedBox.On = Config.Get("WantedBox", "Enabled", true);
            PhoneStage.On = Config.Get("Phone", "Enabled", true);
            PhoneScreen.On = Config.Get("Phone", "Weather", true);
            PhoneScreen.White = Config.Get("Phone", "WhiteBody", true);
            RadioWheel.Switch(Config.Get("Radio", "Enabled", true));
            FeedBesideMap.Plain = Config.LookIsGta("Feed");
        }
    }
}
