<img src="Hackathon/IceCold-logo.png" width="220" alt="Ice Cold logo">

# Ice Cold

A snowy battle royale seen from above: 40 yetis, one storm, last one standing. Play alone with bots or online.
Made for the CLAY Hackathon by Lofi the Yeti.

The game was called SnowRoyale before, so the folders and the menus in Unity still use that name.

## What you can do

- **Play online.** Up to 40 fighters in one match. Real players join first and bots fill the empty places.
- **Play with friends.** Host a private lobby and give your friends the short code. You decide when it starts and if bots join.
- **Talk to friends near you.** In a private lobby you can switch on your microphone. In the match only friends within 28 metres hear you, louder when they are closer. The microphone is off until you switch it on.
- **Choose how to play.** Online battle, solo battle, a quick fight of about 2 minutes, or practice without storm and without bots that shoot.
- **Play as a guest or log in.** An account with email and password works on every device. The passwords are kept by Unity's login service, never by the game.
- **Set it up your way.** Picture quality, speed, sounds, a left-handed layout, and sticks, buttons and a small map that you can move, resize and make see-through.
- **Break the boxes.** Half of them are empty. The others hold a random gun or a power-up: a vest with 100 extra health, a speed boost of 15% for 10 seconds, or a UAV that shows everybody on your map for 30 seconds.
- **Collect guns.** 3 pistols, 3 snipers, 3 rifles and 2 grenade launchers. Each one is held in its own way and shows a different amount of the map.
- **Read the map.** The small map shows where you are, the storm and the next safe circle. Tap it to see the whole map.
- **Lock on.** As soon as an enemy is on your screen and in your gun's range, your aim follows them by itself. Point at somebody else to switch. You still have to shoot yourself.
- **Roll out of the way.** A dodge roll in any direction, as fast as you run. For a short moment bullets miss you. Keep pushing to run on afterwards, or let go to stand still.
- **Jump.** Hop over low bullets and land on the snow or on a box.
- **Shoot for real.** Bullets fly straight and gravity pulls them down a little. Hills, trees and boxes stop them.
- **Watch the bots think.** They leave before the storm comes, hide when they are hurt, walk round things, run from grenades and remember where they saw you.
- **Use what you like.** Mouse and keys, two thumbs, or a game controller, also in the menus.
- **Feel the hits.** Every gun pushes, and big guns push up to 3 metres.
- **Escape the avalanche.** The safe circle gets smaller. Outside it the storm hurts you and is hard to see through.
- **Follow footprints.** Every yeti leaves prints of its real feet in the snow, and they slowly fade. The ice keeps no prints.
- **Feel the snow.** The whole map has snow drifts. Deep snow slows you down, the frozen lake is slippery, and running feet kick snow up.
- **Enjoy the light.** Sunbeams, falling snow, soft shadows, and yetis mirrored in the ice.
- **Hear the fight.** With headphones, shots, steps and the storm come from where they happen, all around you. Marks round your yeti point at steps and fights outside the screen. The sounds and the battle music, with strings, horn and trumpet solos, war drums and a big gong, were made with ElevenLabs. N turns them off.
- **Play on cheap phones.** The game turns off heavy light effects and lowers its sharpness by itself when a phone is slow.

It runs in the web browser, on Android and on Windows.

## What comes next

Saved progress for player accounts, login with Google, buildings, clothes for the yetis, and booths where Sui projects can show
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
| Aim | Mouse | Touch the right side and push | Right stick |
| Shoot | Left mouse button | The same, or the Shoot button | Right trigger |
| Jump | Space | Jump button | A |
| Dodge roll | Q or right mouse button | Roll button | B |
| Take a gun | E | Take button | Y |
| Reload | R | Reload button, or by itself | X |
| Whole map | M | Tap the small map | Select |
| Settings | Esc | Gear button | Start |
| Menus | Mouse | Tap | Cross or left stick, A to press, B to go back |
| Sound off and on | N | | |
| Voice off and on (with friends) | V | Microphone button | |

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
