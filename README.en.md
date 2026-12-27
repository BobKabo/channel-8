# Channel 8

[Deutsch](README.md)

Shows the picture and plays the sound from a capture card, in a window or fullscreen, without OBS Studio. Made for the AVerMedia Live Gamer ULTRA S (GC553Pro) and the Switch 2 on Windows 11. Channel 8 cannot record or stream.

eyt tried the first test version with their own card, and it worked. What has been tested and what has not is listed in [docs/abnahme.md](docs/abnahme.md) (German).

## Install

1. Download and run **[Channel8-Setup.exe](https://github.com/BobKabo/channel-8/releases/latest)** from the latest version.
2. Close OBS and other programs that use the card.

When there is a new version, an **Update** button appears in the bar. Your settings are kept. If you do not want to install anything, download `Channel8-ohne-Installer.zip`, extract all of it and run `Channel8.exe`.

On the first start Windows may say "Windows protected your PC" (SmartScreen) because the program is not signed. Click **More info**, then **Run anyway**.

If your console outputs HDR, set HDR to "On" in the settings. Channel 8 does not switch by itself.

## Language

English and German. Channel 8 follows the language of Windows, you can change it in the settings under "Language". The log and the copied report are in German.

## Design

There are two designs in the settings: **eyt.to** and **Clippy**. Clippy is modeled on the look of [KevOnFire's Clippy](https://github.com/KevOnFire/clip-manager), with an adjustable gradient and accent color.

## Keys

| Key | Action |
|---|---|
| Move mouse | Show the bar |
| Mouse wheel, arrow up/down | Volume (with Ctrl in steps of 1) |
| M | Mute |
| F11, F, double-click | Fullscreen |
| Esc | Close settings, exit fullscreen, never quits the program |
| Q | Choose source |
| Ctrl + , | Settings |
| F3 | Statistics |
| F5 | Reconnect |

## License

GPL-2.0-only, see [LICENSE](LICENSE). Contains parts of OBS Studio and ObsKit.NET (GPL) and NAudio (MIT).
