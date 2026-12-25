# SimplyStrategy

A 3D grand strategy sample game that runs on mobile and PC, made with Unity. Pick any country on the world map, grow it, and hold 25% of the world's development to win.

## What you can do

- **Play any country**, or watch the world play by itself in observer mode at up to 16x speed.
- **Economy:** earn gold and manpower from your provinces, and spend gold to develop them.
- **Armies:** recruit, split and merge armies of up to 10,000 men. Several armies attacking together get a damage bonus.
- **War and peace:** declare war, besiege provinces, and make peace. A truce follows every war.
- **Computer-controlled countries** recruit, fight and expand on their own.
- **Save and load** your campaign.

## Controls

| | PC | Phone |
|---|---|---|
| Move the map | Drag, WASD or arrow keys | Drag |
| Zoom | Mouse wheel, or Q and E | Pinch |
| Select | Left click | Tap |
| Move or attack | Right click, or the Move/Attack button | Hold a finger on a province, or the Move/Attack button |
| Pause | Space | Play/pause button |
| Speed | 1, 2, 3 (1 to 5 in observer mode) | Speed button |
| Go to your capital | Home | |

## Built with

- Unity 6 (6000.6.0f1) and the Universal Render Pipeline
- UI Toolkit for the interface, and the Input System for mouse, keyboard and touch
- GPU instancing for soldiers and cities, and vertex animation for the soldiers

## Where things are

| Folder | What it holds |
|---|---|
| `Assets/!_RTSSample2/Scripts/Gameplay/Realm` | Countries, economy, armies, war, computer players, saving |
| `Assets/!_RTSSample2/Scripts/Gameplay` | Provinces, map, country labels, cities |
| `Assets/!_RTSSample2/Scripts/Core` | Camera, input, time, levels of detail, phone graphics |
| `Assets/!_RTSSample2/Scripts/UI`, `Assets/!_RTSSample2/UI` | The interface |
| `Assets/LgTyLib` | Shared helpers: saving, object pooling, scene loading, audio |

## This repository holds the code only

Models, images, materials and shaders are not included. You can read the code here, but the project will not run as it is after cloning: the map and models will be missing.

## License

The code is under the [MIT License](LICENSE).
