# TS Overlay

A small, free overlay for **TeamSpeak 3** on Windows. See who is in your channel and who is talking, on top of your game — no TeamSpeak plugin needed.

![TS Overlay](docs/overlay.png)

## Features

- **Who's in your channel**, in the same order as TeamSpeak, with a green pulsing light for whoever is talking
- **Whispers** show up in purple, also when they come from another channel ("Whispering to you")
- **Poke and chat notifications** right in the overlay, so you don't have to alt-tab
- **Watch channels**: follow other channels (for example Dispatch or Briefing) in a second block and see who joins or leaves
- Mic off, sound off and away icons
- Click-through, so it never gets in the way of your game
- Move it anywhere, five sizes, transparent/light/normal/dark background
- `Ctrl+Shift+O` to hide or show it
- Tells you when there's a new version and updates in a few clicks

## Download

Get the latest **TS Overlay Setup** from the [Releases page](https://github.com/thomasvdnieuwendijk/ts-overlay/releases/latest), run it and click **Install**.

- Installs for your Windows account only, no admin rights needed
- Updating: run the new setup (or click the update notice) and it closes, updates and restarts TS Overlay for you
- Uninstall from the setup or from Windows Settings → Apps

Requirements: Windows 10 or 11 and the TeamSpeak 3 client (3.x).

## How to use

Right-click the headset icon in your system tray. **Settings…** has all options in one window.

| | |
|---|---|
| Move the overlay | Double-click the tray icon, drag it, press `Esc` to lock |
| Hide / show | `Ctrl+Shift+O` |
| Follow other channels | Tray menu → **Watch channels…** |
| Size, background, notifications | Tray menu → **Settings…** |

## How it works

TS Overlay talks to the **ClientQuery** plugin that comes with TeamSpeak 3 and is on by default. It connects only to your own PC (`127.0.0.1:25639`) and reads the ClientQuery API key from your local TeamSpeak settings, so there is nothing to set up.

Your TeamSpeak data never leaves your PC. The only internet request is the update check, which asks GitHub for the latest release; you can turn it off in the tray menu.

**Can it show who's talking in a watched channel?** No. TeamSpeak only tells your client who is talking in your own channel (and who whispers to you), so that information simply isn't available for other channels.

## Building

No tools to install: `build.cmd` uses the C# compiler that ships with Windows (.NET Framework 4).

```
build.cmd
```

The result is `dist\TS Overlay Setup <version>.exe` and a zip with the changelog.

## Changelog

See [CHANGELOG.txt](CHANGELOG.txt).

## License

TS Overlay is made by **thomas673** and released under the [GNU GPL v3](LICENSE). You may use, study, change and share it; if you share a changed version, it has to stay open source under the same license and keep the credits.

TeamSpeak is a trademark of TeamSpeak Systems GmbH. This project is not affiliated with or endorsed by TeamSpeak.
