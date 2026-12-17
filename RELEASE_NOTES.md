Plug your JBL Charge 5 into your PC with a USB-C cable and get volume keys that work, with every step sounding even.

## What's new in 1.2.0

- **Installs itself.** Just double-click `JBLVolumeControls.exe`, right from your Downloads folder. The first
  time, it copies itself to a safe place on your PC (no admin rights needed) and runs from there, so you can
  delete the download afterwards. "Start with Windows" keeps working even if you move or delete that file.
- **Easy updates.** Opening a newer version closes the old one, replaces it and keeps your settings and
  "Start with Windows".
- **Clearer guide.** The app makes your computer's volume keys and volume bar work. The + and − buttons on
  the speaker itself can't work in cable mode: the speaker doesn't tell the computer when they're pressed.
  The guide now says so.

## What's new in 1.1.1

- **Starts right after you sign in.** "Start with Windows" used to wait in line behind every other startup app,
  so the volume keys could take a few minutes to start working after you turned on your PC. It now uses a
  Task Scheduler task that runs as soon as you sign in. Still no admin rights needed.
- **Nothing to redo.** If you already had "Start with Windows" on, the app switches itself over the first time
  you run 1.1.1.
- **An icon for the app.** `JBLVolumeControls.exe` now shows the blue speaker in File Explorer instead of a
  blank program icon.

## What's new in 1.1.0

- **A real Settings window.** Double-click the tray icon. Pick your speaker and type the minimum and maximum
  volume (in dB); the window explains in plain words what a higher or lower number would do. Quick picks, a chart
  and the current level are there too.
- **Windows 10 support.** Works on Windows 10 and 11, 64-bit and 32-bit, with Windows 10 steps in the guide.
- **Mac version (early, untested).** A menu bar app for macOS 14.2 or later, in the `mac` folder of the
  source code. Build it with `mac/build.sh` and please report how it goes.

## Which file do I download?

- **JBLVolumeControls-v1.2.0.zip**: the app plus an easy step-by-step guide (start here)
- **JBLVolumeControls.exe**: just the app

## Quick start

1. Turn the speaker on. Hold **Play + Bluetooth** for about 10 seconds, until you hear the disconnect sound.
2. Plug the speaker into your PC with a USB-C cable. Pick **Speakers (Zgmicro AUDIO)** as your sound output.
3. Double-click `JBLVolumeControls.exe` (right from Downloads is fine). If you see "Windows protected your PC", click **More info**, then **Run anyway**. It installs itself the first time, so you can delete the download afterwards.
4. Right-click the blue speaker icon by the clock and click **Start with Windows**.

To go back to Bluetooth: keep the cable plugged in and hold **Play + Bluetooth** for about 10 seconds again.

Full guide: [How to connect your JBL Charge 5](https://github.com/thati-bratindra/JBL-Volume-Controls/blob/main/HOW-TO-CONNECT.md)

## What it does

In wired mode the speaker ignores Windows' own volume. JBL Volume Controls watches the volume slider for that one speaker and turns it into an even decibel curve (1% = −50 dB, 100% = 0 dB), applied to each app's volume. Other speakers and headphones aren't touched. No admin rights needed. Windows 10 or 11.

Not affiliated with or endorsed by JBL or HARMAN.
