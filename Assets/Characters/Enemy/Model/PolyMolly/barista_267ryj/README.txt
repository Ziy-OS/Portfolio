Poly Molly — Barista (recipe barista · Poly Molly core 0.2.1)
hash sha256:6dc7248ef5fa3e4baa06a4d9529c73e4849567e1defdff8318d3c58c610f021c
size 1.464 x 1.735 x 0.3077 m (W x H x D) · 2972 triangles
units: 1 unit = 1 metre · +Y up · front +Z · pivot on the ground (y = 0)
receipt: barista_267ryj.pm.json records the recipe, settings, seed and a hash of them
license: Poly Molly Free License — free for commercial use, no credit required; do not resell the files or use them to train AI. https://polymolly.dev/license

Unity 6 (the exporter is tested with 6000.4, Built-in and URP)
  1. Unzip into your project's Assets/ folder (keeps PolyMolly/Editor and PolyMolly/barista_267ryj together).
  2. Unity imports barista_267ryj.fbx; PolyMolly/Editor/PolyMollyPostprocessor.cs then builds barista_267ryj.prefab next to it:
     the palette material (point filter, no mipmaps), 1 collider(s), 0 socket transform(s), 1 unit = 1 m.
  3. If the prefab is missing (scripts compiled after the model), use the menu Tools › Poly Molly › Rebuild prefabs.
  Rig: 25 bones, names Mixamo (prefix "mixamorig:"), T-pose bind. The postprocessor sets Rig › Animation Type = Humanoid with an avatar
     mapped from barista_267ryj.pm.json (25 of Unity's human bones) and imports the test clips (tpose, relaxed, idle, wave, walk, run, sit, carry, chop, drink, eat, sit_drink, sit_eat, sit_desk, drive_low, sit_low, jump_air, swim, talk, interact, pick_up, punch_jab, hit_chest). Humanoid clips (for example
     Mixamo "FBX for Unity, without skin") then play on it with no manual mapping.
