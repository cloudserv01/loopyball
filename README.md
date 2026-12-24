# <img src="assets/icon.png" width="36" alt=""> Loopyball

A little 3D ball that lives on your Windows desktop. It rolls along the taskbar, watches your pointer, wobbles, pops open, falls asleep when you leave, and tucks itself into the tray when you want it gone.

![The ball drops in, looks around, wobbles and opens](assets/play.gif)

- **Real 3D.** Every frame is ray traced in code, with proper lighting and a lid that opens on a hinge. No model files.
- **Real physics.** Pick it up and throw it. It bounces off the edges of the screen.
- **Stays out of your way.** It sits on the desktop, behind your open windows.
- **Lives in the tray.** Minimize it and a tiny version of the ball sits by the clock and wobbles.
- **Light.** One 237 KB program, about 40 MB of memory, and roughly 2 % of one processor core when it is mostly sitting still.
- **No admin rights.** It installs for your account only and makes no network connections once installed.

## Install

You need Windows 10 or 11. In PowerShell:

```powershell
irm https://raw.githubusercontent.com/cloudserv01/loopyball/main/install.ps1 | iex
```

Or download this repository, unzip it, and run this in its folder:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

The program is built on your PC with the compiler that comes with Windows. It starts when you sign in. You can turn that off in the menu.

## Play with it

| Do this | What happens |
| --- | --- |
| Click | It hops |
| Double-click | It opens |
| Drag and let go | You throw it |
| Hover | It shows the time, CPU, memory and uptime |
| Right-click | The menu |
| Middle-click | It jumps into the tray |
| Click the tray icon | It comes back, or hides again |

Leave it alone and it finds something to do: rolling, hopping, wobbling or opening. After five minutes without mouse or keyboard it falls asleep. If your processor is working very hard, it shakes and turns red.

## The menu

<img src="assets/menu.png" height="300" alt="Right-click menu"> &nbsp; <img src="assets/stats.png" height="300" alt="Stats bubble">

- **Look:** five color schemes
- **Size:** small, medium, large or huge
- **Roam around:** turn this off and it stops rolling off on its own
- **Always on top:** off by default. Turn it on to keep the ball in front of your windows.
- **Click through:** clicks pass through the ball to whatever is behind it. Use the tray icon to turn it off again.
- **Hide during full-screen games:** on by default

![All five looks](assets/looks.gif)

**Can't see the tray icon?** Windows puts new icons behind the **^** arrow. Drag it out next to the clock to keep it visible.

## Commands

With the ball running, you can control it from a script or a shortcut:

```powershell
& "$env:LOCALAPPDATA\Loopyball\Loopyball.exe" open
```

| Command | |
| --- | --- |
| `open`, `wobble`, `hop`, `roll` | Do a trick |
| `hide`, `show` | Into the tray, and back |
| `look red` | Change color: `red`, `blue`, `gold`, `purple` or `loopy` |
| `autostart`, `autostart off` | Start with Windows, or not |
| `stop` | Exit |

Settings are kept in `%APPDATA%\Loopyball\settings.ini`.

## Uninstall

```powershell
irm https://raw.githubusercontent.com/cloudserv01/loopyball/main/uninstall.ps1 | iex
```

This removes the program, its settings, the Start menu shortcut and the sign-in entry.

## Build it yourself

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `dist\Loopyball.exe`. There is nothing else to install. The ball, its physics and the menu are in `src/Loopyball.cs`. The animations above come from `src/Demo.cs`: run `Loopyball.exe demo <folder>` to draw the frames.

## Tested on

Windows 11 with one monitor at 100 % scaling. Windows 10, several monitors and other scaling levels should work but have not been tested yet.

## Credits

A fan-made desktop toy, inspired by the classic catching ball from the games. It is not affiliated with, or endorsed by, Nintendo, Game Freak or The Pokémon Company, and it uses none of their files. Their names and designs belong to them.

The font is [Press Start 2P](https://fonts.google.com/specimen/Press+Start+2P), under the SIL Open Font License (`fonts/PressStart2P-OFL.txt`). The code is under the [MIT license](LICENSE).
