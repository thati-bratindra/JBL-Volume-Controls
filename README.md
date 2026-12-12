# JBL Volume Controls

Working, even-feeling volume keys for a JBL Charge 5 plugged into a Windows PC with a USB-C cable.

In its wired (USB audio) mode, the Charge 5 shows up in Windows as **Speakers (Zgmicro AUDIO)**
and ignores Windows' own volume, so the volume slider and volume keys do nothing.
JBL Volume Controls fixes that: it watches the Windows volume slider for that one speaker and
sets each app's volume to match, on a decibel curve that sounds even across the whole range.

| Slider | Level  |
|-------:|-------:|
| 0%     | silent |
| 1%     | −50 dB |
| 50%    | −25 dB |
| 100%   | 0 dB   |

With the default −50 to 0 dB range, each 2% volume-key step is 1 dB. Mute also silences the speaker.

- Only changes the chosen speaker. Your other speakers and headphones are left alone.
- No admin rights, and nothing extra to install.
- Follows new apps as they start playing, and reconnects when the speaker is plugged back in.
- Tray menu: current level, Pause, Start with Windows, Edit settings, Exit.

**New to this?** Follow the easy step-by-step guide: [How to connect your JBL Charge 5](HOW-TO-CONNECT.md).

## Download

Get `JBLVolumeControls.exe` (or the zip with the guide) from the
[Releases](https://github.com/thati-bratindra/JBL-Volume-Controls/releases) page.

## Build from source

```powershell
git clone https://github.com/thati-bratindra/JBL-Volume-Controls.git
cd JBL-Volume-Controls
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

`build.ps1` uses the C# compiler that comes with Windows (.NET Framework 4.x).
`install.ps1` copies the app to `%LOCALAPPDATA%\Programs\JBLVolumeControls`, makes it start with
Windows and starts it. `uninstall.ps1` undoes that. `make-release.ps1` builds the release exe and zip.

## Settings

`%APPDATA%\JBLVolumeControls\settings.ini` is created the first time the app runs.
Saved changes apply right away.

```ini
device = Speakers (Zgmicro AUDIO)
min_db = -50
max_db = 0
```

- `device`: the speaker's name as shown in Sound settings (a partial name also works).
- `min_db`: level at 1%. Raise it (e.g. −40) if low settings are too quiet; lower it (e.g. −60) for finer steps at the bottom.
- `max_db`: level at 100%. App volume can only turn sound down, so 0 is the maximum.

Other speakers that ignore Windows' volume can work too: set `device` to their name.

## Good to know

- Every app on the speaker is set to the same volume, so changes made in the Windows Volume mixer
  are undone the next time the slider moves.
- Exiting leaves app volumes where they are, so nothing suddenly plays at full volume.
- Don't run it alongside another tool that also sets app volumes; they will fight.
- `JBLVolumeControlsProbe.exe` (built alongside the app) shows the speaker, the slider position,
  the expected volume and each app's actual volume. `JBLVolumeControlsProbe.exe --set 30` moves
  the slider to 30% first, which is handy for testing.

## Project layout

| File | What it does |
|------|--------------|
| `src/Program.cs` | Starts the tray app (one copy at a time) |
| `src/TrayApp.cs` | Tray icon, menu, settings reload |
| `src/VolumeController.cs` | Connects to the speaker and keeps app volumes in line with the slider |
| `src/DecibelCurve.cs` | Slider position → volume |
| `src/Settings.cs` | Reads and creates `settings.ini` |
| `src/AudioDevices.cs` | Finds output devices by name |
| `src/CoreAudioInterop.cs` | Windows audio API declarations |
| `src/Autostart.cs` | "Start with Windows" |
| `src/TrayIcons.cs` | Draws the tray icon |
| `src/Probe.cs` | The diagnostic tool |

## License

[MIT](LICENSE). Not affiliated with or endorsed by JBL or HARMAN; JBL and Charge 5 are their trademarks.
