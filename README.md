## CATastrophe

A third-person cat stealth game where you play as a cat trying not to get caught by the workers. The goal is to reach the cat's bed on the third floor. Use movement, stealth, and telekinesis to avoid and distract the Café workers.

## Technical Overview
**Engine:** Unity 6.3
**Programming Language:** C#

## Gameplay Preview

**Player Movement**
Walk
![Walk](GIFs/Walk.gif)


**Core Mechanics**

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











