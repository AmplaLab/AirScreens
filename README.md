# AirScreens

**Head-tracked virtual screens for the XREAL Air 2 on Windows.** · [Português](README.pt-BR.md)

Nebula for Windows was discontinued, and on a PC the Air 2 became "just one more monitor". AirScreens creates up to
three real Windows monitors and draws them in the glasses, fixed in space: turn your head to look at the next screen.

> Independent project, not affiliated with XREAL. Tested only with the **XREAL Air 2**, on a Windows 11 laptop and on a **ROG Xbox Ally**.

## Features

- **1, 2 or 3 screens** in an arc, or one **ultrawide** screen (3840×1080). They are real Windows monitors: mouse,
  windows and the taskbar work on them as usual.
- **120 frames per second in the glasses**, no tearing, with the head-tracking sensor read 1000 times per second.
- **Size, gap, height and curvature** (from flat to wrapped around your head), in the settings window and by shortcut.
- **Recenter** brings the screens in front of you, up and down too (works lying down).
- Filter against **shaking with music**: the speakers in the temples vibrate the motion sensor.
- Glasses off your face: the screens wait **2 minutes**, then go away and your windows return to the normal screens.
- The Windows display layout is saved and **always restored** on exit, even after a crash.
- **Glasses snapshot** (Ctrl+Alt+P) in Pictures\AirScreens: what your eye sees, plus every screen from the front.
- **Controller** shortcuts (ROG Ally or any Xbox controller): hold View + Menu and press a button; every function is on the controller.
- **English and Portuguese**: follows the Windows language; you can switch in the settings window.

## Install

1. Download `AirScreens_Setup_x.y.z.exe` from [Releases](../../releases) and run it. Everything is included (no .NET
   install needed).
2. If the **Parsec Virtual Display Driver** is missing (free, signed by Parsec), the installer offers to download it
   from Parsec's website and install it. That is why it asks for administrator rights.
3. Plug the glasses into a USB-C port with video output, set Windows to **Extend** (Win+P), put the glasses on and look
   straight ahead for about 2 seconds while it calibrates.

## Shortcuts

On the ROG Ally (Gamepad mode), tapping a back button (M1/M2) twice recenters. For the other shortcuts, tap the back button,
let go and press the button from the table within 3 seconds. For adjustments (size, gap, height, curvature and mode) one tap is enough
for several presses in a row.

| Keyboard | Controller (holding View + Menu, or after a back button tap) | Action |
|---|---|---|
| Ctrl+Alt+0 | A | recenter |
| Ctrl+Alt+M | B | move the mouse to the screen you are looking at |
| Ctrl+Alt+↑ / ↓ | ↑ / ↓ | bigger / smaller screens |
| Ctrl+Alt+→ / ← | → / ← | spread apart / bring together |
| Ctrl+Alt+P | Y | glasses snapshot |
| Ctrl+Alt+Q | right stick click | exit |
| | X | glasses only (on / off) |
| | RB / LB | next / previous mode |
| | RT / LT | screens higher / lower |
| | left stick click | curvature |

Double-click the tray icon to open the **settings**.

## Build

Requires the .NET 10 SDK (Windows, x64).

```powershell
dotnet test tests\AirScreens.Tests
dotnet publish src\AirScreens.csproj -c Release -r win-x64 --self-contained true -o publish-instalador
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\AirScreens.iss
```

How it works, in short: the Parsec driver creates the virtual monitors (`src/Vdd`), Desktop Duplication captures them
(`src/Render`), the glasses' motion sensor is read over HID (`src/Imu`, `src/Tracking`), and Direct3D 11 draws the
screens on the glasses' own display, which is fenced off from the mouse and from windows (`src/Input`). User-facing
text lives in `L.T("português", "English")` calls; source comments are in Portuguese.

## Contributing

Tests with **other glasses** (Air, Air 2 Pro, Air 2 Ultra, One), **other computers** and **other languages** are very
welcome. Open an *issue* with your glasses model, your computer and what happened; the log is at
`%LOCALAPPDATA%\AirScreens\airscreens.log`.

## Credits

- Glasses sensor protocol: [xrealAirLinuxDriver](https://github.com/TheJackiMonster/xrealAirLinuxDriver) (MIT).
- Virtual display driver interface: [parsec-vdd](https://github.com/nomi-san/parsec-vdd) (MIT); driver by
  [Parsec](https://parsec.app).
- Libraries (full list and licenses in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)):
  [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (MIT),
  [HidSharp](https://www.zer7.com/software/hidsharp) (Apache 2.0).

XREAL, Air 2 and Nebula are trademarks of XREAL, used here only to say what AirScreens works with.

## License

[MIT](LICENSE).
