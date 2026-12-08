<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:070d1f,55:16305e,100:2b5fa8&height=220&section=header&text=The%20Magic%20of%20Moore%20Isle&fontColor=f2d36b&fontSize=50&fontAlignY=36&animation=fadeIn&desc=A%20pixel-art%20murder%20mystery%20on%20a%20haunted%20island&descSize=18&descAlignY=56&descAlign=50" alt="The Magic of Moore Isle" width="100%" />

<img src="Assets/Resources/TitleScreen/Orca%20Sprite.png" alt="Orca" width="140" />

<a href="https://github.com/Ungter/Orca-Game"><img src="https://readme-typing-svg.demolab.com?font=Press+Start+2P&size=15&duration=3200&pause=900&color=F2D36B&center=true&vCenter=true&width=620&lines=Someone+killed+the+guardians.;Win+their+trust.+Collect+their+clues.;A+lighthouse+is+a+sailor's+night+guide." alt="Someone killed the guardians." /></a>

<br />

![Unity](https://img.shields.io/badge/Unity-6000.6.0f1-000000?style=for-the-badge&logo=unity&logoColor=white)
![URP](https://img.shields.io/badge/URP-17.6-2b5fa8?style=for-the-badge&logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-game_code-512BD4?style=for-the-badge&logo=csharp&logoColor=white)
![Input System](https://img.shields.io/badge/Input_System-1.20-4c4c4c?style=for-the-badge)
<br />
![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20macOS%20%7C%20Linux-6e5494?style=flat-square)
![Status](https://img.shields.io/badge/status-in%20development-f2d36b?style=flat-square)
![Last commit](https://img.shields.io/github/last-commit/Ungter/Orca-Game?style=flat-square&color=2b5fa8)
![Repo size](https://img.shields.io/github/repo-size/Ungter/Orca-Game?style=flat-square&color=16305e)

</div>

---

## 📖 The story

Word has been going around the archipelago that someone killed the four guardians who keep watch
over it. Ollie phones you late one night and sends you out on the open water to find out what
happened, with one piece of advice: *a lighthouse is a sailor's night guide.*

On Moore Isle, Orca's spirit is waiting at the dock. The other guardians came back as spirits too,
and none of them will talk to a stranger for free. Win their trust, collect their clues, and work
out what they spell at the Orca statue.

<details>
<summary><b>Spoilers: who did it</b></summary>
<br />

Ollie. He wanted Panther's orb, and the profits that come with the islands' magic, and he sent you
as a distraction because he never expected the guardians to come back. At the lighthouse he vanishes
in a blast of blue light, and you hunt him across the sea from the lantern while Orca gathers the
guardians' spirits to help.

</details>

## 👻 The cast

<table>
  <tr>
    <td align="center" width="25%"><img src="Assets/Sprites/Orca_ghost_heads.png" width="72" alt="Orca" /><br /><b>Orca</b><br /><sub>Guide and guardian. Leads the way or follows you.</sub></td>
    <td align="center" width="25%"><img src="Assets/Sprites/Ghost_antelope_head.png" width="72" alt="Antelope" /><br /><b>Antelope</b><br /><sub>Doesn't tolerate fools. Find his dice, then beat him at 21.</sub></td>
    <td align="center" width="25%"><img src="Assets/Sprites/iguana_ghost_heads.png" width="72" alt="Iguana" /><br /><b>Iguana</b><br /><sub>The alchemist. Wants her grimoire and her potions back.</sub></td>
    <td align="center" width="25%"><img src="Assets/Sprites/Panther_ghost_heads.png" width="72" alt="Panther" /><br /><b>Panther</b><br /><sub>Magician and scholar. Lost his wand, still loves a trick.</sub></td>
  </tr>
</table>

## 🧩 Minigames

| Where | Game | How it works |
| --- | --- | --- |
| Antelope's door | **Twenty-one** | Stop the three-sided die to move 1 to 3 tiles, taking turns with Antelope. Whoever takes the last tile loses, and Orca knows the winning stops. |
| The alchemist's house | **Potion hunt** | Follow the map on Iguana's letter to five potions soaking in the moonlight. Every border you cross costs a step. |
| The forest | **Dig site** | Hit **Space** while the needle is in the gold zone to dig up Panther's wand. |
| The magician's house | **Hat trick** | Keep your eye on the panther as the hats swap, feint and spin. |
| The Orca statue | **Anagram** | Drag (or type) the letters of the guardians' clue words into the riddle they spell. |
| The lighthouse | **The final game** | From the lantern, raise walls of light on a hex board to trap Ollie, and call on the guardians' spirits. Three stages: the island, the sea and the fog. |

## 🎮 Controls

| Action | Mouse + keys | Keyboard only |
| --- | --- | --- |
| Move | `W` `A` `S` `D` | `W` `A` `S` `D` |
| Look / turn the camera | Mouse | `J` `L` |
| Jump | `Space` | `Space` |
| Interact / talk | `E` | `E` |
| Continue talking | `Enter` or click | `Enter` |
| Inventory | `I` | `I` |
| Open an item | `1`-`5` | `1`-`5` |
| Pause / keybinds | `Esc` | `Esc` |

Pick the control mode under **SETTINGS** on the title screen or the pause menu. `H` hides the
controls panel.

## 🛠️ Getting started

1. Install **Unity 6000.6.0f1** through Unity Hub.
2. Clone the repo and open the folder in Unity Hub.
3. Open `Assets/Scenes/SampleScene.unity` and press **Play**.

Edit-mode tests live in `Assets/Editor`: run them from **Window > General > Test Runner**.

<details>
<summary><b>🐞 Debug tools</b></summary>
<br />

Press **backtick** to toggle the debug window, or **Esc** to close it.
Use **Finish** beside a minigame to complete it without playing through it.
Digging completion uncovers the buried reward for normal pickup.
The optional **Speed hack** toggle keeps the existing 5x movement and noclip:
**WASD** moves, **Shift** rises, and **Ctrl** descends. It stays enabled when
the window closes, until toggled off. Debug options reset with the scene.

</details>

## 📚 How it's made

[`breakdown.md`](breakdown.md) walks through every system, from the pixel font and the dialogue box
to the final game's music and fog, and names the files involved so you can jump straight to the code.

## 👥 Credits

| Role | Names |
| --- | --- |
| Programmers | Ted, Eshan |
| 3D Artist | Xander |
| Artists | Alex, Max |
| Special Guest Artist | Reece |

<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:2b5fa8,45:16305e,100:070d1f&height=120&section=footer" alt="" width="100%" />

</div>
