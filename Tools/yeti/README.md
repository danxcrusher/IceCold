# Making the yeti light

The yeti model has 630,000 triangles and no bones, far too much for a phone. These small Node.js scripts make a copy
with 5,000 triangles that fits the bones of the animations. Nothing has to be installed besides Node.js.

1. Make a folder `newyeti/in` here and unpack the model into it (`base_basic_pbr.fbx` and its pictures).
2. `node --max-old-space-size=3000 thin.js newyeti/in/base_basic_pbr.fbx newyeti/low.json 5000`
3. `node --max-old-space-size=3000 bake.js`
4. Copy `YetiNew.json`, `YetiNewSkin.png` and `YetiNewBumps.png` to `Assets/SnowRoyale/Characters/Yeti`.
5. In Unity, choose SnowRoyale > Dress Fighters As Yetis in the menu.
