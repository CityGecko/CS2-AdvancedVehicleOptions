## Note on AI assistance
Parts of this mod were developed with the help of AI (Claude by Anthropic). All changes are reviewed and tested in the game by the author before a release. The preview image and the icons of the passenger, subway and tram cars were drawn with Microsoft Copilot and adjusted with the help of Claude.

# Advanced Vehicle Options evo (Cities: Skylines II)

Change how the vehicles of your city drive, what they carry, what they look like and which of them appear.
Same idea and layout as [Advanced Vehicle Options](https://github.com/CityGecko/CS-AdvancedVehicleOptions) for
Cities: Skylines, written new for Cities: Skylines II.

The spiritual successor of Advanced Vehicle Options for Cities: Skylines. Many thanks to SamsamTS for the idea and the original AVO, which now lives on in Cities: Skylines II.

Download: [Paradox Mods](https://mods.paradoxplaza.com/mods/173476/Windows)

## What you can change
- **Driving:** maximum speed, acceleration, braking, turning
- **Properties:** capacity, spawn probability of private cars, size class, goods of trucks
- **Spawning:** on or off for each vehicle
- **Colours:** colour sets, own colour instead of the line or company colour
- **Suspension and environment:** springs, dampers, lean, nod, road wear, noise, air pollution

It covers the vehicles of the game, of DLCs and of mods.

## How to use it
1. Open the window with the AVO button at the top left (or in the game's "Universal Mods" menu, see options) or with Shift+Alt+O.
2. Choose a vehicle in the list and change its values. A yellow dot marks changed vehicles.
3. Or click a vehicle in the city and choose *Show in AVO* in its info panel.

Keys while the mouse is over the window: arrow up and down walk through the list, Space switches spawning, Delete empties
the search field. Everywhere else these keys belong to the game.

*Manage values* in the window: use your changes for all cities or for this city only, export and import them, or apply one
of the two built-in presets.

- **Realistic values:** see [docs/REALISTIC-VALUES.md](docs/REALISTIC-VALUES.md) for the numbers and the traffic measurements.
- **Workshop mod vehicles at game standard:** vehicles from mods get at most the speed, acceleration, braking, turning and
  suspension stiffness of the game's own vehicles of the same kind. The option *Normalize all workshop vehicles* does the
  same permanently, for new mods too. It is on by default.

## Good to know
- The city loads without AVO. All vehicles then have the game's own values again.
- Switching spawning off is for new vehicles. *Remove driving* and *Remove parked* clear the old ones.
- Two mods that change the same value of a vehicle get in each other's way. Use only one of them for it.
- The values belong to the vehicle type, not to a single building.

## How it works inside
After loading a city AVO remembers the original values of each vehicle prefab and then writes the changed ones to its
components (`CarData`, `TrainData`, `PersonalCarData`, `DeliveryTruckData`, `SwayingData` ...). Before each change the
originals are restored, so nothing adds up. No patches (Harmony).

- Values for all cities: `ModsData\AdvancedVehicleOptions\VehicleData.xml`
- Values of one city: in the savegame, skipped by the game when AVO is missing
- Log: `Logs\AdvancedVehicleOptions.log`

Both folders are in `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II`.

## Translations
23 languages as CSV files in `AdvancedVehicleOptions/Translations` (Crowdin format). All except English and German are
machine translated; corrections are welcome.

## Build
Requires the Cities: Skylines II modding toolchain (installed from the game's options) and Node.js. Run `npm install` once
in `UI`, close the game, then:

    .\build.ps1

The build deploys to `...\Cities Skylines II\Mods\AdvancedVehicleOptions`.

## License
GNU General Public License v3 or later, see [LICENSE](LICENSE). All code was written new for Cities: Skylines II; no code of
other mods is used.
