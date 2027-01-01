# Retest of white spots in land vegetation

English version of [docs/handoff/foliage.md](../../handoff/foliage.md). If the two differ, the Chinese file is the current one.

When the camera is pulled back, a small patch of white light sometimes appears in rows of crops. With units, buildings, weapon effects and the interface turned off, and only sky, terrain and vegetation kept, it can still be photographed repeatedly on Hanover Plain. Distant reeds and tree crowns also have isolated white spots. The earlier work on terrain textures and sandbags did not cover these materials.

## Cause and fix

With multisample anti-aliasing, a triangle less than one pixel wide may cover only one of the sub-samples. When values are interpolated at the pixel centre, the sample position can fall outside the triangle. The original colour, height and occlusion could be extrapolated along a very short edge to a very large value, and bloom then magnified it. The fixes below keep the image quality, anti-aliasing, view distance and bloom.

- [Row crops](../../../shaders/crop.gdshaderinc) use the fact that each primitive of `CropMesh.Leaf` and `Tube` shares one base colour, and fix the base colour, kind and distance. Height shading and snow are mixed only within the valid range, and occlusion is calculated from the same height.
- [Distant grass and reeds](../../../shaders/grass.gdshaderinc) pass the stalk and ear colours per blade. The weights of ear colour, snow cover and leaf coordinates are limited, and degenerate normals use a fallback direction. The difference in colour between stalk and ear, snow, lodging, wind and close-up highlights are kept.
- [Tree crowns and branches](../../../shaders/tree.gdshaderinc) limit the interpolated leaf colour and occlusion to the original range of the vertex colours, so no abnormal brightness is brought into the tree material.
- Camera positions and render settings were kept the same in every test. After changing only the crops, the farmland was fine again, but three frames at Hakata Bay still had white spots. After also changing the grass, the reeds were fine, and the tree crowns still had one white spot. After finally treating the crowns, that frame was fine too.

## Running it again

On Windows, run with PowerShell 7 and the full exported game. The script uses the game’s own capture and test viewport, and writes the results to a separate `shots/foliage-*` folder.

```powershell
./tools/land/foliage-check.ps1 -Game $gameExe
./tools/land/foliage-check.ps1 -Game $gameExe -Resolution 2560x1440
```

The script checks the screenshot size, the render log and 96 fixed camera positions. The parameters are `q=3 qfar=4 pause gap=3 parts=Sky,Terrain,Plant`. For each pixel of the JPG, brightness is (R + 2G + B) / 4. A frame is marked for a look if a pixel has a brightness of at least 218 and a blue channel of at least 190, and is at least 36 above the mean of the eight neighbours made by offsets of 0 or 8 pixels horizontally and vertically. The outer 9 pixels of the image are ignored. The thresholds apply only to these two sets of daytime shots without combat.

| Scene | Before, 1440×900 | After, 1440×900 | After, 2560×1440 |
| --- | ---: | ---: | ---: |
| Hanover Plain m091, three moves across farmland | 19/60 | 0/60 | 0/60 |
| Hakata Bay m145, moving across wetland and woods | 3/36 | 0/36 | 0/36 |

Run on an RTX 5070 Ti with Vulkan and the packaged Windows version. Another retest used 60 scattered camera positions each at Otumba, Hanover Plain, Yangcun and Hakata Bay. At 1440×900 the new version showed no similar bright spot in any of the 240 frames. These are samples of particular scenes. They do not cover every map, weather, graphics card or combat effect.
