# Chinese and Russian fleets in the 2020s naval battles

English version of [docs/handoff/naval-m2-east.md](../../handoff/naval-m2-east.md). If the two differ, the Chinese file is the current one.

[Ship types and shapes](../../../tools/sea/m2/east.mjs) are organised as 9 Chinese and 8 Russian types. The era covers several batches of ships, and the name pool contains ships that served during it. Year limits apply per ship type; the delivery, repairs, hull number changes and retirement dates of individual ships of a type are not simulated. The Russian groups available in this era do not include a carrier. The nuclear submarines of both nations take part only in conventional naval combat.

## Shandong

The Chinese carrier is the Type 002 Shandong, hull number 17. Delivered in December 2019; see [the Chinese Ministry of National Defence’s commissioning report](https://eng.mod.gov.cn/xb/News_213114/TopStories/4856960.html). The island and deck layout follow [CSIS’s introduction to Shandong](https://chinapower.csis.org/china-aircraft-carrier-type-001a/) and [ship photographs published by the Ministry of National Defence](https://eng.mod.gov.cn/xb/News_213114/TopStories/16394983.html).

- Based on this game’s ski-jump deck rules for Admiral Kuznetsov, with a redrawn deck outline, two-level command windows, island antennas, radar and close-in defence platforms. The foredeck does not have the hatches of the heavy Russian anti-ship missiles. The two lifts are on the starboard side, one ahead of the island and one behind it. The bow uses one simplified take-off line, and the stern has an angled landing area.
- The fixed air group in this game is 16 J-15s for air superiority, 8 in the bomb-carrying attack version, 8 with anti-ship missiles, and 8 anti-submarine helicopters. The three roles share the J-15 airframe. The helicopters are represented by the Z-9, and no early warning group is simulated separately. The numbers and the split of roles are game settings.
- The close-in defences are three CIWS guns and three anti-aircraft missile launchers. Public sources give different capacities for the launchers; 18 each is used, following [CSIS’s table](https://chinapower.csis.org/china-aircraft-carrier-type-001a/). The gun shape and firepower keep this game’s 30 mm CIWS model.

## Surface fleet and submarines

| Ship type | How it appears in the game |
|---|---|
| 055, 052D | 112 and 64 universal launch cells respectively. Uses the shorter flight deck of the first batch of 052Ds. The 055 has twin hangars. Each type sets aside 16 cells for anti-ship missiles and uses the rest for air defence; the short-range air defence launcher is placed separately. [Naval News shipbuilding report](https://www.navalnews.com/naval-news/2020/08/shipyard-in-china-launched-the-25th-type-052d-and-8th-type-055-destroyers-for-plan/) |
| 054A, 056A, 022 | The 054A keeps its single hangar; the 056A has a helicopter deck but no permanent aircraft. The 022 keeps the twin-hull shape, with one outer envelope for buoyancy and collision. [Type 056 series](https://www.navalnews.com/naval-news/2020/06/china-commissioned-its-ninth-type-056-corvette-so-far-in-2020/) |
| 093, 039A, 636 | Represent nuclear-powered submarines and two conventional submarine flotillas. Underwater movement and detection keep the existing rules; air-independent propulsion is not simulated separately. Some submarine numbers are game group identifiers. [US Naval War College report on the Chinese submarine force](https://www.govinfo.gov/content/pkg/GOVPUB-D208-PURL-gpo245980/pdf/GOVPUB-D208-PURL-gpo245980.pdf) |
| 1144.2, 1164 | Keep the hulls and weapon layout of the two heavy surface ships of the previous era. The name pool of the 1164 keeps only Marshal Ustinov and Varyag. |
| 22350, 20380 | The 22350 uses the early universal VLS fit. The 20380 is the anti-aircraft missile version after the first ship. Both can carry a Ka-27. [Project 22350](https://www.navalnews.com/naval-news/2020/05/severnaya-shipyard-launched-3rd-gorshkov-class-frigate-for-russian-navy/) and [Project 20380](https://www.navalnews.com/naval-news/2020/12/steregushchiy-class-corvette-aldar-tsydenzhapov-commissioned-with-russias-pacific-fleet/) |
| 21631 | Small shallow-draught missile ship with one main gun and eight launch cells. The game loads only the anti-ship version of Kalibr. [Project 21631 series](https://www.navalnews.com/naval-news/2024/06/russia-launches-final-buyan-m-class-corvette-fitted-with-kalibr-cruise-missiles/) |
| 885M, 949A, 636.3 | Use Oniks, Granit and Kalibr respectively as anti-ship missiles. The 885M is represented by Kazan. Submarine missiles keep the existing underwater launch simulation; the launch gear is not reproduced tube by tube. [Project 885M](https://www.navalnews.com/naval-news/2020/12/russias-yasen-m-class-submarine-kazan-test-fires-oniks-missile/) and [record of new Russian submarine deliveries](https://www.navalnews.com/naval-news/2022/01/russian-navy-commissioned-new-ssbn-ssgn-and-ssk-in-late-2021/) |

## Game estimates and checks

The guns keep existing data of similar calibre and rate of fire. The main guns of the 055, 052D and 22350 use the single-barrel Xr13a, the 054A and 056A use Xr76a, and the 20380 and 21631 use Xr10. The two Russian frigate types use the existing SET-40 to represent light anti-submarine torpedoes. Some close-in weapons, antennas and sensors keep models or parameters from older ships. Sonar, electronic warfare, structural parameters and ammunition effectiveness contain estimates. When checking ship types, do not treat these parameters as performance data of the real ships.

Raw meshes at two levels of detail were generated in memory for 17 ship types to check vertices, gun mounts and weapon positions, and to verify the launch cells and missile counts of the three types with mixed VLS loads. The travel of both Shandong lifts clears the island, and the centres of all six close-in weapon positions lie outside the flight deck outline. Take-off and landing, groups and naval combat resolution are covered by the overall checks.
