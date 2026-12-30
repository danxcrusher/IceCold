<img src="Hackathon/SnowRoyale-logo.png" width="220" alt="SnowRoyale logo">

# SnowRoyale

A snowy battle royale seen from above: 30 yetis, one storm, last one standing. Play alone with bots or online.
Made for the CLAY Hackathon by Lofi the Yeti.

## What you can do

- **Play online.** Up to 30 fighters in one match. Real players join first and bots fill the empty places.
- **Find guns in the snow.** 3 pistols, 3 snipers, 3 rifles and 2 grenade launchers. Each one is held in its own way and shows a different amount of the map.
- **Lock on.** The lock button follows one enemy in your gun's range, and aiming by hand gets a small helping push. You still have to shoot yourself.
- **Roll out of the way.** A dodge roll in any direction. For a short moment bullets miss you.
- **Feel the hits.** Every gun pushes, and big guns push up to 3 metres.
- **Escape the avalanche.** The safe circle gets smaller. Outside it the storm hurts you and is hard to see through.
- **Follow footprints.** Every yeti leaves prints of its real feet in the snow, and they slowly fade. The ice keeps no prints.
- **Feel the snow.** The whole map has snow drifts. Deep snow slows you down, the frozen lake is slippery, and running feet kick snow up.
- **Enjoy the light.** Sunbeams, falling snow, soft shadows, and yetis mirrored in the ice.
- **Hear the fight.** Shots, steps and the storm come from the side they happen on. All sounds are made by our own code. M turns them off.
- **Play on cheap phones.** The game turns off heavy light effects and lowers its sharpness by itself when a phone is slow.

It runs in the web browser, on Android and on Windows.

## What comes next

Player accounts with saved progress, buildings, clothes for the yetis, and booths where Sui projects can show
themselves (with their permission). The game does not use the Sui network yet.

## How it is made

Unity 6 with C#. Online matches use Unity's Netcode for GameObjects and Unity's multiplayer services. The game was made
by a beginner together with an AI helper (Claude).

## Open the project

1. Clone this repository (about 150 MB).
2. In Unity Hub, install Unity **6000.7.1f1** (add Android Build Support if you want to make the phone app).
3. Add the folder in Unity Hub and open it. The first time takes a while.
4. Open `Assets/SnowRoyale/Scenes/Arena.unity` and press Play.

| | Computer | Phone | Controller |
|---|---|---|---|
| Move | WASD | Left stick | Left stick |
| Aim | Mouse | Right stick | Right stick |
| Shoot | Left mouse button | Push the right stick, or the Shoot button | Right trigger |
| Lock an enemy | F or right mouse button | Lock button | Left trigger |
| Dodge roll | Space | Roll button | B |
| Take a gun | E | Take button | Y |
| Reload | R | By itself | X |
| Sound off and on | M | | |

## Where things are

| Folder | What is inside |
|---|---|
| `Assets/SnowRoyale/Scripts` | The game's code |
| `Assets/SnowRoyale/Weapons` | One file per gun with its numbers, and the gun models |
| `Assets/SnowRoyale/Characters` | The yeti |
| `Assets/SnowRoyale/Map` | The snow map |
| `Assets/SnowRoyale/Editor` | Tools that build the guns, the map and the arena |
| `Tools/yeti` | Scripts that made the yeti light enough for phones |
| `Map For Artist` | Pictures and sizes for making buildings and trees |

## Working together

- Make your own branch and open a pull request. Do not work on `main` directly.
- Only one person at a time should change `Arena.unity`, because two versions of a scene are hard to join.
- Keep new models light. The goal is 30 fps on very cheap phones, 60 on low budget phones and up to 120 on faster ones.
- Read `Assets/SnowRoyale/CREDITS.txt` before sharing the game or its models with anybody else.
