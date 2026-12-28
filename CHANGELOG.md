# Changelog

## 1.1.0 - 2026-12-28

Answer to the report "vehicles drive faster than the road allows": they do, as the game intends. Its speed signs show half the speed vehicles may drive (a road signed 40 km/h lets cars drive 80 km/h). Neither AVO nor another mod causes it.

**Speeds match the road signs**
- AVO now shows all speeds at the scale of the signs: km/h halved; mph following the North American signs in a North American city, else the km/h signs in mph.
- A small "i" next to the max speed explains it, with examples in your unit.
- Option "Match speeds to road signs" (on by default) switches back to the game's own values.
- Only the display changes: stored values, exported files and savegames stay the same. A number you noted before this version is now twice as fast if you type it again; a blue note appears when a typed speed is more than 1.5 times the game's value.

**Small window**
- Speed limit of the lane next to the speed: "Vehicle driving at 30 km/h, allowed 40 km/h". It is the limit the game uses, also when mods like Road Builder set it, and doubled on an emergency drive, as in the game. Cars, buses, trucks, trains, trams, subways and ships.

**Realistic values**
- The speeds are now meant as on the signs (a truck at 90 drives like a real truck on a road signed 90). Up to 1.0.0 they made vehicles half as fast as real ones.
- Cars keep their speed and get calmer acceleration and braking; realistic max speeds where the game is faster than reality (bicycles, trams, subways, cargo trains, ships). Cars drive about an eighth slower on average (measured).
- Apply the realistic values again to get the new ones.

**Log**
- A line when the shown vehicle is clearly faster than its lane allows.
- After loading a city: speed limits of all lanes compared with their roads, the speed of every road and track, and the value of every speed sign.

AI Disclaimer: With release of Advanced Vehicle Options evo 1.1.0, parts of this mod have been co-authored by Anthropic Claude. All commits are reviewed, confirmed and tested by myself on my own machine/in my local environment. The preview image and the icons of the passenger, subway and tram cars were drawn with Microsoft Copilot and adjusted with the help of Anthropic Claude.

## 1.0.0 - 2026-12-22, first release

The vehicle editor known from Cities: Skylines, written new for Cities: Skylines II. For game version 1.7.

**Vehicles**
- All vehicles of the game, of DLCs and of mods in one list with categories and search. Trailers and carriages are listed under the vehicle that pulls them.
- Driving: maximum speed, acceleration, braking, turning (slow and fast).
- Properties: capacity (people, cargo, garbage, mail, water, work per trip), spawn probability of private cars, size class, goods of trucks.
- Suspension: springs, dampers, lean in curves, nod when braking.
- Environment: road wear, noise, air pollution.
- Colours: edit, copy and remove colour sets; own colour instead of the line or company colour.
- Spawning on or off per vehicle, with a warning when a service or a good is left without a vehicle.
- Trains, trams, subways and buses with trailers: carriages follow the engine (can be switched off).

**Window**
- Large window with all values, small window that can dock next to the game's info panel.
- "Show next in the city" follows the next vehicle of the type and shows what it is doing. The counts tell how many vehicles are not visible (garage, depot).
- "Show in AVO" in the info panel of a vehicle.
- Remove driving or parked vehicles, per vehicle or category.
- Keys while the mouse is over the window: arrow up/down, Space (spawning), Delete (empties the search field). Shortcut for the window: Shift+Alt+O, can be changed. The AVO button sits at the top left or, by option, in the game's "Universal Mods" menu.
- Units follow the game's setting (km/h or mph).

**Manage values**
- Values for all cities or for this city only (saved with the city).
- Export with a tag, import, automatic backups.
- Realistic values: realistic maximum speed, calmer acceleration and braking.
- Workshop mod vehicles at game standard, once as a preset or always with the option "Normalize all workshop vehicles" (on by default).

**Vehicles from mods**
- Link to the page of the mod on Paradox Mods, opened in the game.
- Broken preview pictures are detected and replaced by an icon of the game.

**Languages**
- 23 languages. All except English and German are machine translated; corrections are welcome.

AI Disclaimer: With release of Advanced Vehicle Options evo 1.0.0, parts of this mod have been co-authored by Anthropic Claude. All commits are reviewed, confirmed and tested by myself on my own machine/in my local environment. The preview image and the icons of the passenger, subway and tram cars were drawn with Microsoft Copilot and adjusted with the help of Anthropic Claude.
