# Russian and Chinese fleets in the 2001–2010 naval battles

English version of [docs/handoff/naval-m0-east.md](../../handoff/naval-m0-east.md). If the two differ, the Chinese file is the current one.

Ship types and shapes are in [east.mjs](../../../tools/sea/m0/east.mjs). Russia and China have nine types each. The names are representative ships available across the whole era. Automatic ship selection filters by the service window of each type in [maps.mjs](../../../tools/sea/m0/maps.mjs). Refits, transfers, renaming and the month of commissioning are not simulated ship by ship. Except for small craft bought in groups, the pool of ship names limits the number of ships. Ships of the same type use one set of game data.

## Russia

The scope of the fleet follows [the naval section of the Swedish Defence Research Agency’s 2011 assessment](https://sv-4.ptn.foi.se/rest-api/report/FOI-R--3474--SE#page=120) and [the US Naval Institute’s review of the Russian Navy](https://www.usni.org/magazines/proceedings/2012/march/renaissance-russian-navy). Older ships such as the Udaloy and Sovremenny classes keep their existing hulls and main equipment, with the names changed to representative ships of this era.

| Ship type key | State chosen | Main choices |
| --- | --- | --- |
| `ur_kuz` | Project 1143.5 Admiral Kuznetsov | The ski-jump bow, angled deck, starboard island and two lifts are drawn separately. The Su-33s are split into an air superiority group and an armed strike group, with Ka-27s. The fixed air group in the game is estimated from the number of available aircraft. |
| `ur_kir` | Project 1144.2 Pyotr Velikiy | One twin 130 mm gun at the stern. Two kinds of surface-to-air missile and a generic rapid-fire gun approximate the long- and short-range defences of the different batches. |
| `ur_sla` | Project 1164 Moskva, Marshal Ustinov, Varyag | Keeps the existing Project 1164 heavy anti-ship missile model and performance. The dates when each ship changed missiles are not split out. |
| `ur_sov` | Project 956 Sovremenny class | Keeps the two twin main guns, fore and aft. |
| `ur_uda` | Project 1155 Udaloy class | Twin hangars, two helicopters. The arrangement of the round launcher units at the stern was corrected, so that bow and stern together have eight groups. |
| `ur_tar` | Project 1241.1M Tarantul III class | Small missile boat, keeps the existing four-missile fit. |
| `ur_osc` | Project 949A Oscar II class | Nuclear-powered cruise missile submarine. Only representative boats of this era are used; Kursk is not listed. |
| `ur_vic` | Project 671RTM series, Victor III class | The existing nuclear attack submarine model stands for the boats of the series still in service. |
| `ur_kil` | Project 877 Kilo class | Conventionally powered torpedo submarine, keeps the existing pressure hull estimate. |

The carrier’s outline, ski-jump and aircraft follow [the overview of the Kuznetsov class](https://en.wikipedia.org/wiki/Kuznetsov-class_aircraft_carrier) and [the history of Admiral Kuznetsov](https://en.wikipedia.org/wiki/Russian_aircraft_carrier_Admiral_Kuznetsov). The cruisers follow [a Russian cultural institution’s description of a model of Pyotr Velikiy](https://ar.culture.ru/en/subject/model-tarkr-pyotr-velikiy), and the submarines follow [NTI’s summary of Russian submarine types](https://www.nti.org/analysis/articles/russian-submarine-models/).

## China

This era includes early imported ships, home-built air defence ships and conventional submarines. Both 956Es still keep the aft main gun; the fit of the later 956EM is not used. The aircraft carrier that entered service only in the next era is not included. Ship types, batches and relative dates follow [the 2010 report of the US Congressional Research Service](https://www.everycrsreport.com/files/20101201_RL33153_687f44dc9b89fc6de4dc375a2fded19facdb6bc7.pdf#page=25), [the study of the Chinese navy published by the US National Defense University](https://ndupress.ndu.edu/portals/68/documents/books/chinese-navy.pdf#page=144) and [the US Naval Institute’s review of air defence destroyers](https://www.usni.org/magazines/proceedings/2021/june/air-defense-destroyers-plan).

| Ship type key | State chosen | Main choices |
| --- | --- | --- |
| `uc_052c` | First batch, Lanzhou and Haikou | Four radar arrays; round launchers in six groups at the bow and two at the stern, six cells per group, 48 missiles in all. |
| `uc_052b` | Guangzhou, Wuhan | Hull lines close to the 052C, with single-arm launchers, rotating radar and four groups of anti-ship missile launch boxes. |
| `uc_054a` | The six ships before the end of 2010 | 32 square launch cells, single hangar, single funnel. In the game all cells count as anti-aircraft missiles. |
| `uc_956` | Hangzhou, Fuzhou | The first imported batch of the Sovremenny class, in Chinese paint. The helicopter uses the generic Ka-27 family model. |
| `uc_051` | Type 051B Shenzhen | The state before the major refit: twin hangars, twin 100 mm main gun, short-range anti-aircraft missiles and four twin light guns. |
| `uc_022` | Type 022 twin-hull missile boat | Wave-piercing bows on both sides, blue-grey outer plating, sloped wheelhouse and two launch boxes at the stern. Collision and flooding are calculated with one shared hull envelope; the two hulls have no separate buoyancy. Boat numbers are sequential game numbers. |
| `uc_039` | Song class | Uses the smooth sail and sail planes of the later boats. The stepped sail of the first boat is not made separately. |
| `uc_091` | Han class, later boats | Uses boats 403 to 405. Shares the game’s Chinese heavy torpedo with the Song class, treated as a representative fit for the whole period. |
| `uc_636` | First imported batch of Project 636 | Two conventionally powered submarines. Armed with torpedoes only; the missile load of the later 636M is not used. |

For the escort service of Wuhan and Haikou, see [the Ministry of National Defence’s recollection of the first escort group](https://www.mod.gov.cn/gfbw/wzll/hj/4887519.html?big=fan). Other references: [history of the Type 051B](https://www.seaforces.org/marint/China-Navy-PLAN/Destroyers/Type-051B-Luhai-class-DDG.htm), [Type 054A ship names and delivery dates](https://www.seaforces.org/marint/China-Navy-PLAN/Frigates/Type-054A-Jiangkai-II-class.htm), [AFCEA’s introduction to the missile catamaran](https://www.afcea.org/signal-media/west-22/catamarans-glide-through-chinese-waters?hl=en-US) and [the list of conventional submarines in a hearing annex of the US-China Economic and Security Review Commission](https://www.uscc.gov/sites/default/files/2023-04/April_13_2023_Hearing_Transcript.pdf#page=135).

## Values and checks

- The modelled length is the game waterline length. Displacement, draught, speed, crew and weapon loads are representative values from public overviews and similar ships. Protection, damage, noise, detection, countermeasures, number of fire-control channels and purchase points are all game estimates. Changed physics records begin with “估” (estimate); ships that keep an old physics record keep its original source.
- Main guns, shipboard CIWS and some search equipment reuse existing models. The Chinese single 100 mm and 76 mm guns are approximated with `Xr10` and `Xr76a`; the ships’ rapid-fire CIWS reuses `a63`. Sensor combinations, fire-control performance and torpedo batches of each ship are simplified.
- The 052C uses the six-round circular launch unit in [nv_iron10.js](../../../tools/sea/bake/gen/nv_iron10.js). When checking the vertex values and shape labels of the high- and low-detail hulls, the two places on the 052C should be 36 and 12, the 054A should be 32, and Admiral Kuznetsov should have four groups of 48 each. The torpedo tubes on each side of the four large Chinese-built ships should all be triple.
- [deck.mjs](../../../tools/sea/bake/deck.mjs) derives the lifts, parking obstacles, landing strip and take-off line from the flight deck layout. Admiral Kuznetsov uses one game take-off line, and the model does not draw jet blast deflectors. The lift platforms on either side of the island do not overlap the island’s obstacle area.
