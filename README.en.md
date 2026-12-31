# TinyTails

[简体中文](README.md) · **English**

Pick a desktop companion to follow your pointer. Try a cat, a fox, or a rabbit that hops faster as you move the mouse.

TinyTails builds on [Cat Cursor by brocketdesign](https://github.com/brocketdesign/cat-cursor). Build for [Mac](#build-on-mac) or [Windows](#build-on-windows) to try pointer following, autonomous roaming, window interactions, five species-specific gaits and adaptive rendering. The original downloads below predate these updates.

![Characters running and talking](docs/demo.gif)

## Original Cat Cursor downloads

**[Download for Mac](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip)** · macOS 14 or later, Apple Silicon and Intel

**[Download for Windows](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip)** · Windows 10 or 11, new and a little less tested

[Watch the video](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

## Install on a Mac

1. Download and open the zip, then drag **Cat Cursor** to your Applications folder.
2. Open it. macOS blocks it the first time, because the app isn't registered with Apple (that needs a paid developer account).
3. Go to **System Settings > Privacy & Security**, scroll down and click **Open Anyway**. You only do this once.

## Install on Windows

1. Download the zip, right-click it and choose **Extract All**.
2. Open **Cat Cursor.exe**. Windows shows a blue warning, because the app isn't signed (that needs a paid certificate). Click **More info > Run anyway**.

For framework-dependent builds of TinyTails, install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) for Windows x64.

The cat's icon sits next to the clock, and Control-Alt-Shift-C turns it on or off. To remove the app, quit it from that icon and delete the file.

## Turning it off

The app asks for no permissions and never goes online. On a Mac, to turn the cat off, press Control-Option-Command-C or use its menu bar icon. Quitting brings your normal arrow back.

## What it does

![Every reaction](docs/reactions.png)

Clicks, scrolling, purring and dizzy falls have soft sound effects, and each animal has its own voice. Turn them on or off in the app's icon menu, or set the volume in the **Cursor** tab.

It also has a ball of yarn you can throw around the screen (in the same menu).

## Toys

![Batting yarn, stalking a wind-up mouse, swatting a feather, hugging a plush fish](docs/toys.png)

Leave the mouse alone for a few seconds and your cat starts to play. Pick its toy in the **Cursor** tab: a ball of yarn, a wind-up mouse, a feather, a plush fish, a surprise, or nothing.

## 12 characters

![The built-in characters](docs/characters.png)

## 6 superheroes

![Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound](docs/heroes.png)

Move fast or click to see their powers: lightning, fire, ice, earthquakes, shadow smoke and stars. They're at the end of the **Styles** row. You can also give a cape, a hero suit or a power to your own characters.

On Windows, click the middle mouse button or select **Both paws** in Studio to trigger the selected power’s signature move. Turn on **Show bones** to see how the legs, ears, tail and cape move together.

[Watch them in action](https://www.youtube.com/shorts/15-0VEQwVsY)

## Your language

![The language picker, where every language has its own meow](docs/languages.png)

English, 简体中文, Français, 日本語 and Español. The app follows your computer, and the speech bubble at the top of its window changes it.

Yours isn't there? Click the speech bubble, then **Create a language…**. You get a small text file to translate, and **Add a language…** puts it in the app right away. To share it with everyone, see [how to translate](Languages/README.md).

## Make your own

Change the colours, pattern, eyes, ears, tail and accessories, use any emoji or your own picture, or press **Surprise me**. The app's icons change to match.

The settings come in two designs, red yarn and golden cat parts. Switch between them at the top of the window.

![The settings in both designs](docs/make-your-own.png)

## Build it yourself

### Build on Mac

On macOS 14 or later with Xcode Command Line Tools installed, run `./build.sh --no-install`. This recreates `build/` with a universal `TinyTails.app` for Apple Silicon and Intel, plus `TinyTails.zip`. Launch with `open build/TinyTails.app`. Omit `--no-install` to install in `~/Applications`.

Select **Autonomous** in Studio or the menu bar, then drag another app’s window. Your pet runs up, grips the edge and lets go when you release it. Short drags may end before it catches up. Stickers only roam. TinyTails reads window geometry and other metadata. It never captures the contents or moves another app’s window.

Open **Settings** to preview three window interactions, choose a toy, adjust volume and set separate desktop and preview frame limits. Sound starts muted for new users. Trigger a hero’s signature move with the middle mouse button or **Both paws** in Studio.

| File | What's in it |
|---|---|
| `Pose.swift` | The moves |
| `Rig.swift` | The bones |
| `Renderer.swift` | The GPU drawing |
| `Follower.swift` | Reactions to the mouse |
| `Style.swift` | The built-in characters |
| `Powers.swift` | The superheroes' powers |
| `Toys.swift` | The toys, and how they are played with |
| `Play.swift` | The two designs of the settings, and the Mac menu |
| `Lang.swift` | Languages, with one file each in `Languages/` |

### Build on Windows

Install the .NET 10 SDK on Windows. From the repository root, run `dotnet build windows -c Release`. Keep the files in `windows/bin/Release/net10.0-windows/` together when running this build.

To create a single Windows x64 executable with the app icon, run these PowerShell commands from the repository root after building.

```powershell
Start-Process 'windows/bin/Release/net10.0-windows/TinyTails.exe' -ArgumentList '--icon', 'windows/cat.ico' -Wait
dotnet publish windows -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o windows/out
```

On first launch, TinyTails copies settings, custom styles, pictures and added languages from `%APPDATA%\Cat Cursor` to `%APPDATA%\TinyTails` if the new folder does not exist. The originals are preserved.

`windows/out/TinyTails.exe` needs the .NET 10 Desktop Runtime. For a larger standalone file, replace `--self-contained false` with `--self-contained true -p:IncludeNativeLibrariesForSelfExtract=true`.

On first launch, TinyTails imports Cat Cursor preferences, styles, pictures and languages, preserving the originals. Custom styles are saved in `~/Library/Application Support/TinyTails/styles.json`. Launch with `--frame-trace` to write CPU time before submission and available Metal GPU timings to `frames.csv` in the same folder.

Run `./build.sh --test` to rebuild the universal binary and run headless checks in a temporary profile. On a Mac with a desktop, run `./build.sh --no-install` followed by `TINYTAILS_DIR=$(mktemp -d) build/TinyTails.app/Contents/MacOS/TinyTails --logictest` to include menu and audio playback checks.

`promo/` draws the video and pictures, and `promo/sound.py` makes every sound and the music.

## Credits

[brocketdesign](https://github.com/brocketdesign/cat-cursor) created the original Cat Cursor code and artwork from scratch, inspired by the "Cat cursor" concept by [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899).
