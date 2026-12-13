# CATastrophe

A third-person cat stealth game where you play as a cat trying not to get caught by the workers. The goal is to reach the cat's bed on the third floor. Use movement, stealth, and telekinesis to avoid and distract the Café workers.

## Technical Overview
**Engine:** Unity 6.3

**Programming Language:** C#

## Gameplay Preview

### Player Movement

Navigate the Café and find a route to the objective.

Walk - WASD

<img src="GIFs/Walk.gif" width="300">

Sprint - SHIFT

<img src="GIFs/Sprint.gif" width="300">

Jump - SPACE

<img src="GIFs/Jump.gif" width="300">

Crouch - C

<img src="GIFs/Crouch.gif" width="300">


### Telekinesis

Target nearby objects (turn cyan when selected), grab them, hold them for a limited time, and throw them to distract Workers.

Grab - E

<img src="GIFs/Grab.gif" width="300">

Hold

<img src="GIFs/Hold.gif" width="300">

Throw - Q

<img src="GIFs/Throw.gif" width="300">


### Enemy States

Enemies use NavMesh to navigate and player detection to patrol the environment and chase the cat when spotted. Thrown objects generate noise that can attract enemies. They will investigate noise before returning to patrol.

Patrol

<img src="GIFs/EnemyPatrol.gif" width="300">

Chase

<img src="GIFs/EnemyChase.gif" width="300">

Investigate

<img src="GIFs/EnemyInvestigate.gif" width="300">

## Architecture Summary
This project uses component-based architecture. Individual scripts are responsible for specific gameplay systems.

**Core Systems**
| Syestem   | Purpose |
|-----------|---------|
| Player Controller  | Handles movement and navigation | 
| Telekinesis Controller | Handles object targeting, grabbing, holding, and throwing |
| Grabbable Objects | Manages throwable objects and broadcasts noise events after impact to alert guards (workers)|
| Guard AI | Uses a state-based behaviour system and NavMeshAgent for patrol, chase, and investigation states|
| Health & Energy | Both systems use ScriptableObjects to store and update the player's health or energy respectively |
| Health Trigger | Detects a collision with the player's collider and the collider of the GameObject it is attached to (Player-Worker) and applies damage |
| Victory / Loss UI | Displays victory panel when the player reaches the bed or loss panel if the player's health reaches zero |

## Running The Build
### Option 1: Unity Play
Use the link below:

https://play.unity.com/en/games/1d09f0ff-bf1c-44cc-98fe-7550769dad40/catastrophe-wip 

### Option 2: Opening the Unity Project
1. Download or clone the project repository
2. Open Unity Hub
3. Select **Add Project** and locate the project folder
4. Open the project using Unity 6.3
5. Press Play in the Unity Editor

## Credits and References
### Models
Southport Art Studio. (2023, October 4). Little cat [3D model]. Sketchfab. https://sketchfab.com/3d-models/little-cat-1e6f360989b04b53a393f398d5372205 

CUTES Part One by J-Toastie [CC-BY] via Poly Pizza

### Animations (all from Mixamo, applied to Little Cat)
Crouch Idle, Walk Crouch Forward Right, Walking, Fast Run

### Audio
apinasaundi. (2017, October 26). found matress hit [Sound effect]. Freesound. https://freesound.org/people/apinasaundi/sounds/405705/

Botha9johann. (2015, October 29). Glass plate lands on floor [Sound effect]. Freesound. https://freesound.org/people/botha9johann/sounds/326669/ 

InspectorJ. (2018, January 12). Cat, Screaming, A.wav [Sound effect]. Freesound. https://freesound.org/people/InspectorJ/sounds/415209/ 

Meditation Ambience SFX. (2022, June 30). COFFEE CUP SOUNDS EFFECTS SLIDING, PUT DOWN [Video]. YouTube. https://www.youtube.com/watch?v=A2zba7hIDtc 

### Software and packages
Unity 6.3 LTS (6000.3.10f1); Cinemachine; Input System; ProBuilder.

### License note
Mixamo characters and animations are used under Adobe’s Mixamo terms (free for use in projects with an Adobe account).

















