# SnowRoyale

A snowy battle royale seen from above: 30 yetis, one storm, last one standing. Play alone with bots or online.

## Open the project

1. Clone this repository (about 150 MB).
2. In Unity Hub, install Unity **6000.7.1f1** (add Android Build Support if you want to make the phone app).
3. Add the folder in Unity Hub and open it. The first time takes a while.
4. Open `Assets/SnowRoyale/Scenes/Arena.unity` and press Play.

Move with WASD, aim and shoot with the mouse, take a gun with E.

## Where things are

| Folder | What is inside |
|---|---|
| `Assets/SnowRoyale/Scripts` | The game's code |
| `Assets/SnowRoyale/Weapons` | One file per gun with its numbers, and the gun models |
| `Assets/SnowRoyale/Characters` | The yeti |
| `Assets/SnowRoyale/Map` | The snow map |
| `Assets/SnowRoyale/Editor` | Tools that build the guns, the map and the arena |
| `Map For Artist` | Pictures and sizes for making buildings and trees |

## Working together

- Make your own branch and open a pull request. Do not work on `main` directly.
- Only one person at a time should change `Arena.unity`, because two versions of a scene are hard to join.
- Keep new models light. The goal is 30 fps on very cheap phones, 60 on low budget phones and up to 120 on faster ones.
- Read `Assets/SnowRoyale/CREDITS.txt` before sharing the game or its models with anybody else.
