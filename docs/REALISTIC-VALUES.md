# AVO evo "Realistic values": values and decisions

As of 19 December 2026, game version 1.7.0f1. Real-world references and sources (Q1-Q23) are in the research for AVO 1.10:
`docs/AVO-REALISTIC-VALUES-research-and-decisions.md` in the repository of AVO for Cities: Skylines.

## How the game uses the values (decompiled code)
- Speeds are real m/s, shown as km/h; acceleration and braking are m/s². No conversion as in Cities: Skylines is needed.
- But the speed signs show half of the speed limit of a lane: signed 40 km/h = 80 km/h for the vehicles (also on tracks).
- Acceleration drops with speed: `acceleration * InverseSmoothStep(maxSpeed, 0, speed)`, i.e. full at 0, half at half the
  maximum speed, 0 at the maximum (`VehicleUtils.CalculateSpeedRange`). The set value is the starting acceleration.
- Braking is the planned braking (stops, bends, distance): `v² / (2 * braking)`.
- A vehicle with trailers or carriages uses the lowest value of all its parts (`CarNavigationSystem`, `TrainNavigationSystem`).
- Emergency runs may drive at twice the speed limit (`GetSpeedLimitFactor`); acceleration and braking stay the same.
- The route search uses the maximum speed: slow vehicles may choose other routes.
- Private cars below 80 km/h are not picked for new households and some outside traffic (`noSlowVehicles`).

## Why not only the speed
A car of the game reaches 50 km/h in about 2 s (8 m/s²). In Cities: Skylines the vanilla values were already plausible,
so "moderate" there left them alone. Here one level changes speed, acceleration and braking, with more acceleration and
braking than everyday driving to limit the cost for the traffic flow.

## Values (km/h, m/s², m/s²)
The maximum speed is meant as on the speed signs: AVO stores twice the value (since 1.1.0). The game's signs show half
the speed vehicles may drive (EU_Speedlimit40 = 80 km/h, Small Road 80, Highway 200-240; proven in the log on 28 December
2026), so a truck at 90 drives like a real truck on a road signed 90. Up to 1.0.0 the table values were stored as they are,
which made every vehicle half as fast as its real counterpart compared with the signs. Acceleration and braking of road vehicles are set half way between the game's value and
the one in the table: geometric mean, in steps of 0.5 (car 8 -> 5.5 instead of 3.5). Rail vehicles and ships get the full values.

| Kind | Speed | Acceleration | Braking |
|---|---|---|---|
| Private cars, motorcycles, taxis | 180 | 3.5 | 6 |
| Private cars above 250 km/h in the game (muscle cars) | 220 | 4.5 | 7 |
| Car trailers | 100 | 2.5 | 6 |
| Private vehicles below 80 km/h in the game (scooter) | 45 | 2.5 | 5 |
| Bicycles, e-scooters | 25 | 1 | 3 |
| Police | 200 | 4.5 | 7 |
| Ambulance | 140 | 3 | 6 |
| Fire engine | 100 | 2 | 5 |
| Vans (cargo up to 8 t, post, prisoner transport, small maintenance vehicles) | 140 | 2.5 | 5 |
| Hearse | 150 | 2.5 | 5 |
| Trucks, garbage, road maintenance | 90 | 1.5 | 4.5 |
| Bus | 80 | 1.5 | 4 |
| Evacuation bus | 100 | 1.5 | 4 |
| Tram | 70 | 1.5 | 2 |
| Subway | 90 | 1.5 | 2 |
| Passenger train | 200 | 1.5 | 2 |
| Cargo train | 100 | 0.8 | 1.2 |
| Ships | 50 | 0.6 | 0.9 |
| Ferries, fishing boats | 40 | 0.8 | 1.2 |

Unchanged: aircraft, helicopters, rocket, work vehicles on their own site, turning, everything else.

The values are upper limits: a vehicle that is slower in the game keeps its own value. They are written once, on request,
and are normal AVO values afterwards.

## Traffic measurements
Same savegame reloaded for every run, measured by AVO (`TrafficMeterSystem`),
19 December 2026. Minutes 3-25 (11:00 to 18:17), one run each:

| Variant | Average speed | Of possible speed | Standing | Cars on roads |
|---|---|---|---|---|
| Game values | 57.7 km/h | 51.1 % | 23.2 % | 3220 |
| A: road vehicles speed only | 48.5 km/h | 47.5 % | 20.6 % | 3550 |
| **B: acceleration and braking half way (used)** | **44.6 km/h** | **43.8 %** | **21.8 %** | **3760** |
| Full values of the table | 38.3 km/h | 37.3 % | 26.1 % | 4030 |

Decision (19 December 2026): variant B. It is an optional extra for players who want a bigger challenge. Traffic is slower but not more congested than with the game's values, and starting
and stopping look normal in the game. Only cars on roads are measured, not rail vehicles and ships.

### Since 1.1.0: speeds as on the signs
The 19 December runs used the table speeds as game values (half the real speed compared with the signs). With the speeds
doubled, cars keep the game's maximum speed and only get the calmer acceleration and braking. Measured on 28 December
2026 with another savegame (Karl's city), same savegame reloaded for both runs, minutes 7-46 (01:32 to 14:23):

| Variant | Average speed | Of possible speed | Standing | Cars on roads |
|---|---|---|---|---|
| Game values | 60.7 km/h | 54.7 % | 18.8 % | 3120 |
| **Realistic values (1.1.0)** | **52.9 km/h** | **47.4 %** | **21.4 %** | **3520** |

Cars drive about an eighth slower on average (-13 %); the hint in the window says so.

## Open
- Harbours and stations: to be checked in the game.
- Speed limits of waterways are not known yet (tracks: as on the signs, tram 160 = 80, train 320 = 160).
