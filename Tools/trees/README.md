# Making the trees light

Each tree model has a million triangles, far too many for a phone. These small Node.js scripts make copies of 1,300 to
2,800 triangles and paint them from the full models. Nothing has to be installed besides Node.js.

1. Unpack the four models here into the folders `t1` (tall pine), `t2`, `t3` and `t4` (the twisty trees).
2. For each of them, for example t2: `node prep.js t2 2500`, then `node --max-old-space-size=3000 run_t2.js`,
   then `node --max-old-space-size=2000 light.js t2 3500` (1900 for t1).
3. `node pack.js`
4. Copy `Trees.json` and `Trees.png` to `Assets/SnowRoyale/Props/Trees`.
5. In Unity, choose SnowRoyale > Build New Trees in the menu, and then SnowRoyale > Place Scenery.
