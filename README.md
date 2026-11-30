<p align="center">
  <img src="docs/icon.png" width="128" alt="Silvy's Training Arena icon">
</p>

<h1 align="center">Silvy's Training Arena</h1>

<p align="center">
  A small pixel-art hack-and-slash built on top of Unity's Roll-a-Ball tutorial.
  Silvy, a ball with a floating sword, fights her way through three waves of slimes.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6000.3-7b4fbf?logo=unity&logoColor=white" alt="Unity 6000.3">
  <img src="https://img.shields.io/badge/Render-URP-ff6ad5" alt="URP">
  <img src="https://img.shields.io/badge/C%23-.NET-4de8ff?logo=dotnet&logoColor=white" alt="C#">
  <img src="https://img.shields.io/badge/Platform-Windows-3b6cff?logo=windows&logoColor=white" alt="Windows">
  <img src="https://img.shields.io/badge/License-MIT-ff3e8a" alt="MIT license">
</p>

<p align="center">
  <a href="https://drive.google.com/file/d/1prt859noYtNQty8UxjS-vbqobySOEh0b/view?usp=sharing"><b>Download (Windows)</b></a>
  ·
  <a href="https://github.com/luminolous/Silvy-Training-Arena/issues">Report an issue</a>
</p>

<p align="center">
  <img src="docs/preview/main-menu.png" width="49%" alt="Main menu">
  <img src="docs/preview/gameplay.png" width="49%" alt="Gameplay">
</p>

## Gameplay

Clear three waves of slimes (10, 18, then 30). Each slime drops points when it dies. You have 5 hearts, and the run ends when you lose them all.

- The sword slashes in an arc and aims at the nearest slime on its own. Every hit has a 10% chance to crit for double damage.
- The spin attack hits everything around you and has a 5 second cooldown.
- Dashing makes you pass through slimes.
- Slimes sometimes drop a sword buff, at most once per wave. It makes the sword longer for 10 swings. When the swings run out, time slows down and you can throw the sword with **F**. The throw pierces every slime in its path.
- If you finish a wave without taking damage, you get 10 bonus points.

<p align="center">
  <img src="docs/preview/buff-cutin.png" width="49%" alt="Buff pickup cut-in">
  <img src="docs/preview/buff-mode.png" width="49%" alt="Buff mode">
</p>

## Controls

| Action | Keyboard & mouse | Gamepad |
| --- | --- | --- |
| Move | WASD / arrow keys | Left stick |
| Rotate camera | Mouse | – |
| Slash | Left click / J | West button (X / □) |
| Spin | Right click / K | North button (Y / △) |
| Dash | Space | South button (A / ✕) |
| Throw sword (buff) | F | East button (B / ○) |
| Pause | Esc | Start |
| Restart after a run | R | Start |

## Running it

**Build:** download the zip from the link above, extract it, and run `Silvy's Training Arena.exe`. Keep the `.exe` next to its `_Data` folder or it won't start. Windows SmartScreen may warn about an unsigned app. Click *More info → Run anyway*.

**From source:** open the project in Unity **6000.3.23f1**, load `Assets/Scenes/MainMenu.unity`, and press Play.

## Credits

- Base project: [Roll-a-Ball](https://learn.unity.com/project/roll-a-ball) from Unity Learn.
- Fonts: [Press Start 2P](https://fonts.google.com/specimen/Press+Start+2P) by CodeMan38 and [Silkscreen](https://fonts.google.com/specimen/Silkscreen) by Jason Kottke, both under the SIL Open Font License. The license texts are in `Assets/Art/Fonts`.
- Sticker art: sourced from Pinterest. The links are in [`Assets/Art/Sticker/README.md`](Assets/Art/Sticker/README.md). The art belongs to its original creators.
- The sprites, VFX, UI, and chiptune sound effects were made for this project.

The code is under the [MIT License](LICENSE). Third-party assets keep their own licenses.
