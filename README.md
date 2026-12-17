# JBL Volume Controls

Working, even-feeling volume keys for a JBL Charge 5 plugged into a computer with a USB-C cable.
For **Windows 10 and 11**, plus an early **macOS** version (see [Mac](#mac-early-version-untested)).

## How to connect your JBL Charge 5

You need:

- your JBL Charge 5 speaker
- a USB-C cable
- a Windows computer
- the app **JBLVolumeControls.exe** (it makes your computer's volume keys work): download it from the
  [Releases](https://github.com/thati-bratindra/JBL-Volume-Controls/releases) page

### Part 1: Turn on cable mode

1. Turn the speaker **on** with the power button.
2. Find these two buttons on top of the speaker:
   - the **Play** button (it has a triangle on it)
   - the **Bluetooth** button (it has the Bluetooth sign on it)
3. Press both buttons at the same time and keep holding them. Count slowly to 10.
4. When the speaker makes its "disconnect" sound, let go.
5. Plug the cable into the speaker. Plug the other end into the computer.
6. Click the speaker picture at the bottom-right of the screen, next to the clock.
   - Windows 11: click the little arrow ( **>** ) next to the volume bar.
   - Windows 10: click the name of the speaker above the volume bar.

   Pick **Speakers (Zgmicro AUDIO)**.

   Can't find it? Unplug the cable and plug it in again.
   Still can't find it? Try a different cable. Some cables can only charge.

While cable mode is on, the speaker only turns on when the cable is plugged in, the power button
won't turn it on, and Bluetooth won't work.

### Part 2: Make the volume keys work

In cable mode, the speaker doesn't listen to the computer's volume. The JBL Volume Controls app fixes that.

The **+** and **−** buttons on the speaker itself don't do anything in cable mode, and no app can change
that: the speaker doesn't tell the computer when they're pressed. Use the volume keys on your keyboard
or the volume bar on the screen instead.

1. Double-click **JBLVolumeControls.exe**. It's fine to open it right from your Downloads folder.
   You might see a blue box that says "Windows protected your PC". That's normal for new apps.
   Click **More info**, then click **Run anyway**.
   The first time, the app installs itself on your computer (no password needed).
   After that you can delete the file you downloaded.
2. Look for a small blue speaker picture next to the clock.
   Can't see it? Click the up arrow ( **^** ) next to the clock.
3. Right-click the blue speaker picture. Click **Start with Windows**.
   Now the app turns on by itself every time the computer starts.
4. Play some music. Turn it up and down with the volume keys or the volume bar.
   **Start quiet!** Turn it up slowly so it isn't too loud.
5. Want to change how it sounds? Double-click the blue speaker picture to open **Settings**.
   - Low volume too quiet to hear? Click **Louder minimum**, or type a higher number (closer to 0)
     in the **Minimum volume** box, like −40 instead of −50.
   - Want it to never get too loud? Type a lower number in the **Maximum volume** box, like −10 instead of 0.
   - Under each box, Settings tells you what a higher or lower number would do.

   Changes happen right away. Click **Restore defaults** to undo them.

### Part 3: Go back to Bluetooth

1. Keep the cable plugged in, with the computer turned on.
2. Press the **Play** button and the **Bluetooth** button at the same time and keep holding them.
   Count slowly to 10.
3. When the speaker makes its "disconnect" sound, let go.
4. Now it's a normal Bluetooth speaker again. You can unplug the cable.

### Uh-oh! Something is wrong

- **The speaker picture next to the clock is grey:** the computer can't find the speaker.
  Do Part 1 again and check the cable.
- **No sound:** right-click the blue speaker picture and make sure **Pause** doesn't have a tick next to it.
  Then make sure the volume isn't at 0.
- **The + and − buttons on the speaker don't change the volume:** that's normal in cable mode.
  Use the volume keys on your keyboard or the volume bar.
- **I want to turn the app off:** right-click the blue speaker picture and click **Exit**.

On a Mac? See [Mac](#mac-early-version-untested) below. The same guide is also in
[HOW-TO-CONNECT.md](HOW-TO-CONNECT.md) and in the release zip.

## What it does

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

With the default −50 to 0 dB range, each 1% of volume changes the sound by 0.5 dB. Mute also silences the speaker.

- Only changes the chosen speaker. Your other speakers and headphones are left alone.
- No admin rights, and nothing extra to install.
- Follows new apps as they start playing, and reconnects when the speaker is plugged back in.
- Tray menu: current level, Settings, Pause, Start with Windows, Exit. Double-click the icon for Settings.

## Download

Get `JBLVolumeControls.exe` (or the zip with the guide) from the
[Releases](https://github.com/thati-bratindra/JBL-Volume-Controls/releases) page.

## Settings

Right-click the speaker icon by the clock and click **Settings** (or double-click the icon).
Everything is explained in the window, and changes are heard and saved right away:

On the left:

1. **Your speaker**: which speaker to control, with a green "Connected" or an orange "not found" message.
2. **General**: Start with Windows and Pause.

On the right:

3. **Volume range**: type the **Minimum volume** and **Maximum volume** in dB (0 is full volume;
   more negative is quieter). Under each box, the window says in plain words what a higher or lower
   number would do, for example "Higher number, like −50: the lowest volume gets about twice as loud".
   Below that: quick picks, a chart of volume % against dB, and the current level.

The app can only turn sound down, never above the speaker's full volume (0 dB).

The same settings live in `%APPDATA%\JBLVolumeControls\settings.ini`, for anyone who prefers a text file.
Saved changes there apply right away too.

```ini
device = Speakers (Zgmicro AUDIO)
min_db = -50
max_db = 0
```

- `device`: the speaker's name as shown in Sound settings (a partial name also works).
- `min_db`: level at 1% ("Minimum volume" in Settings). Raise it (e.g. −40) if low settings are too quiet; lower it (e.g. −60) for finer steps at the bottom.
- `max_db`: level at 100% ("Maximum volume" in Settings). App volume can only turn sound down, so 0 is the maximum.

Other speakers that ignore Windows' volume can work too: pick them in Settings.

## Windows 10 and 11

The same exe runs on both (64-bit and 32-bit). It uses .NET Framework 4, which is built into
Windows 10 and 11. Windows 10 in S mode can't run apps from outside the Microsoft Store.
Where Windows 10 and 11 differ (picking the sound output, the volume mixer), the
[guide](HOW-TO-CONNECT.md) shows both.

## Build from source (Windows)

```powershell
git clone https://github.com/thati-bratindra/JBL-Volume-Controls.git
cd JBL-Volume-Controls
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

`build.ps1` uses the C# compiler that comes with Windows (.NET Framework 4.x), so no SDK is needed.
`install.ps1` copies the app to `%LOCALAPPDATA%\Programs\JBLVolumeControls`, makes it start with
Windows and starts it. `uninstall.ps1` undoes that. `make-release.ps1` builds the release exe and zip.

Run from anywhere else, the app installs itself there too: it closes any other running copy, copies
itself over (replacing an older version), points "Start with Windows" at the new place and starts from
there. To try a build where it is, run `bin\JBLVolumeControls.exe --here`.

## Mac (early version, untested)

`mac/` holds a native menu bar app with the same settings window. **It has not been built or tested
yet**: it was written on Windows. Please try it and report what happens.

macOS has no per-app volume, so it works differently: it captures the sound your apps play
(macOS 14.2 Sonoma or later), mutes the original and plays it to the speaker at the chosen level.
It follows the speaker's volume slider if macOS shows one. If not, the menu bar gets its own slider,
and the app can read the volume keys itself (this needs the Accessibility permission).

```bash
cd mac
./build.sh          # needs Xcode or the Command Line Tools: xcode-select --install
open "build/JBL Volume Controls.app"
```

- The first time, macOS asks to allow **System Audio Recording**. The sound is only passed through
  to the speaker, never recorded or saved.
- The app is not notarized. On another Mac, right-click it and choose **Open** the first time.
- Pick the speaker in the Sound menu in the menu bar. The app only works while it's the sound output.
- Quitting gives the speaker back its own full volume, so turn the volume down first.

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
| `src/SelfInstall.cs` | Installs the app to `%LOCALAPPDATA%\Programs` the first time it's run from elsewhere |
| `src/TrayApp.cs` | Tray icon, menu, settings reload |
| `src/SettingsWindow.cs` | The Settings window and its chart |
| `src/VolumeController.cs` | Connects to the speaker and keeps app volumes in line with the slider |
| `src/DecibelCurve.cs` | Slider position → volume |
| `src/Settings.cs` | Reads and writes `settings.ini` |
| `src/AudioDevices.cs` | Finds output devices by name |
| `src/CoreAudioInterop.cs` | Windows audio API declarations |
| `src/Autostart.cs` | "Start with Windows" (a Task Scheduler task that runs at sign-in) |
| `src/TrayIcons.cs` | Draws the tray icon |
| `src/app.ico` | The exe's icon, made from the tray icon drawing by `make-icon.ps1` (rerun it after changing the drawing) |
| `src/Probe.cs` | The diagnostic tool |
| `src/app.manifest` | Windows 10/11 compatibility, no admin rights, sharp on high-DPI screens |
| `mac/Sources/` | The macOS menu bar app (Swift) |
| `mac/build.sh` | Builds the Mac app |

## License

[MIT](LICENSE). Not affiliated with or endorsed by JBL or HARMAN; JBL and Charge 5 are their trademarks.
