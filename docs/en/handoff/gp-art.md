# Land models for City-States & Warring States

English version of [docs/handoff/gp-art.md](../../handoff/gp-art.md). If the two differ, the Chinese file is the current one.

Sparta, Thebes, Chu, Wei, Qi and the Mauryan Empire have 44 unit types and generals between them. Athens adds four infantry types and one general. Each has six mesh levels across `data/units` and `data/fine`, including a close-up fine level stored separately.

## Greek infantry

The 13 infantry types now in use for Athens, Sparta and Thebes each have a fixed appearance per unit type. The date of a battle does not change the equipment. The five hoplite types share a Corinthian helmet outline with nose guard, cheek guards and a lengthwise horsehair crest. Crests, colours and emblems are artistic choices that make units easy to recognise. They are not evidence of what a whole army wore in any given year.

- Spartiate hoplites `gs_spa` have a black crest, a crimson cloak, a diagonal sword belt, a pale tunic and a red round shield with a bronze-coloured Λ. The back of the cloak deforms with the chest and hip bones. When a man falls, the shader presses the hem down. There is no separate cloth collision.
- The Theban Sacred Band `gt_sac` has two-coloured crests and shields with a club pattern. Both elite units wear bronze muscle cuirasses. `phys/kinds.json` and `tools/gp/spec.json` use the existing `hoplB` protection group.
- The other three hoplite types wear linen armour with shoulder flaps and keep `hopl`. All five hoplite types still use `aspis`. At near and middle distance, Athenian hoplites choose a three-legged, radial or owl design by a per-man marker. At very long range they are simplified to the vertex colours of the base model.
- The light troops have new cloth folds. Thracian peltasts keep their leather caps. Spartan helots wear soft caps and Boeotian peltasts wear broad-brimmed hats.

## Generals of the three city-states

The Corinthian face guards of the three mounted generals have new eye openings and nose guards, with palmette and scroll reliefs on the cheeks. A bronze mount carries the curved crest holder. Separate tufts of hair are visible close up, and the far view is simplified step by step over the six levels. Athens has a lengthwise crest, pale with dark tips. Sparta has a red and black transverse crest. Thebes has a lengthwise crest in indigo with pale markings. The direction and colours of the crest help to tell the factions apart, and every battle uses the same designs. Rider and horse use different parts of the texture atlas. Beards and manes were kept when the old plumes were removed.

## Other factions and base models

- Lacedaemonian hoplites keep the Λ shield on a pale ground. Boeotian hoplites keep the oval shield design with a notch on each side.
- Chu uses vermilion lacquer and black, Wei ochre and gold, Qi purple. Their shields carry cloud, lozenge and curved-line patterns respectively. The tint table keeps the difference in cloth colour between men of one unit.
- The Mauryan Empire uses blue-green, ivory and gold. The turbans of infantry, cavalry, generals, elephant crews and chariot crews are layered meshes bound to each man’s skull. Flower designs are also used on shield faces and on the side panels of the howdahs. The howdahs are slightly widened to fit the crew on both sides.
- Patterns and unit colours are for recognition in the game. Skeletons, weapons and animations reuse existing base models. Turbans only change shape at the four nearer levels; the two farthest keep the simplified outline of the base model. The art scripts do not change combat data.

## Regenerating

You need the Godot 4.8 console program already on the machine and the .NET 10 SDK. Run in PowerShell from the repository root. `$GODOT` is the path of the console program.

```powershell
& ./tools/gp/models.ps1 -GodotPath $GODOT
& ./tools/gp/models.ps1 -GodotPath $GODOT -Only gm
& ./tools/gp/models.ps1 -GodotPath $GODOT -Only greek
& ./tools/gp/models.ps1 -GodotPath $GODOT -Only generals
```

The second line generates only the Mauryan Empire, the third only the 13 Greek infantry types above, and the fourth only the three generals. The five original Athenian packs are kept in `tools/gp/base`, so that Athens and the other city-states can be regenerated repeatedly. They are not loaded into the game. `gk_spa` is kept only for compatibility with old data and for making base models. The script reads `kinds` in `tools/gp/spec.json` and the base model in each `as`. It uses Godot’s built-in WebP codec to repaint the colour textures offline and to change the meshes and the far-view vertex colours. At the end it reads the results back and checks bones, indices, number of levels and animation sets. Intermediate files go under `shots/inspect/gp`; the running game reads only the finished files. After changing a base model, check the UV regions first, especially the chariot and war elephant sub-images and the head bone numbers.
