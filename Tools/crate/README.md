# Making the ice crates

The crate model has 34,000 triangles and one yeti on it. These small Node.js scripts make two light crates of about
500 triangles with the same shape, and fit the four pictures of the crate onto them. Nothing has to be installed
besides Node.js.

1. Make the folders `in` and `out` here. Put the model's `base.obj` and `shaded.png` into `in`, and the four pictures as
   `p1.png` (yeti pulling its mouth), `p2.png` (five yetis), `p3.png` (hang loose) and `p4.png` (meditating).
2. `node crate.js`
3. Copy `out/Crate.json` and `out/Crate.png` to `Assets/SnowRoyale/Props/Crate`.
4. In Unity, choose SnowRoyale > Build Crates in the menu. It also swaps every crate on the map.
