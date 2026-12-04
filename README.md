# My Farm Hallow

A cozy farming RPG in the spirit of Harvest Moon, built solo in **Unity 6 (6000.6.4f1)** with **C#** and URP.

> Screenshots and gameplay video: coming soon.

## Features

- **Day/night cycle and calendar**: 4 seasons of 28 days, weather (rain), sleeping in bed to end the day
- **Farming**: till, plant, water and harvest 7 crops (corn, eggplant, potato, pumpkin, strawberry, tomato, turnip), with growth stages
- **Animals**: chickens and cows to feed, collect eggs and milk
- **Fishing**: cast, wait for the bite, react in time; the catch depends on season and weather
- **Foraging**: seasonal items spawn around the map
- **NPCs, dialogue and quests**: villagers with idle and talk animations, quests with prerequisites and rewards
- **Economy**: inventory, shop stall and shipping bin to sell your harvest
- **Save system**: JSON save with versioning
- **Intro story and tutorial** for new players
- **Editor tooling**: custom menus to build the world, set up animations and capture debug views

## Project structure

```
Assets/
  Scripts/        Gameplay code (GameClock, Land, Inventory, QuestManager, SaveSystem, ...)
  Editor/         Editor tools (world builder, animation setup, test menus)
  Scenes/         Runch.unity (main scene)
  Environment/    Generated meshes, materials and textures
  Resources/      UI kit, placeholder icons, farm animals, NPC animator
  Prefabs/        Player
```

## Opening the project

1. Clone the repo and open it with **Unity 6000.6.4f1** (or a close Unity 6 version).
2. Import the third-party assets below. They are **not included** because their licenses don't allow redistribution:
   - **POLYGON Farm** by Synty Studios (Unity Asset Store) into `Assets/PolygonFarm/`
   - **Mixamo** animations (BoxWalkArc, DigAndPlant, Digging, FishingCast, FishingIdle, Talking, Watering, Waving, Yawn) into `Assets/Animations/Mixamo/`, then run **Farm > Setup Animations**
3. Open `Assets/Scenes/Runch.unity` and press Play.

## Credits

See [CREDITS.txt](CREDITS.txt). UI art: "Racing UI Kit" by Ville Seppanen (CC BY 4.0).

## Author

**Mohamed Ben Saker**, game development student at ISAMM (Tunisia)
