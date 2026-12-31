# TinyTails

[简体中文](README.md) · **English**

A desktop pet for Windows and macOS. Let it follow your pointer or roam on its own, take naps and lend a paw when you move a window.

![Studio preview of a cat pushing and pulling from the side, a rabbit leaning over the top edge and a fox hanging from the bottom](docs/window-help.gif)

[Download source ZIP](https://github.com/ChihayaAnonnn/tiny-tails/archive/refs/heads/main.zip) · [Run on Windows](#build-on-windows) · [Run on Mac](#build-on-mac) · [Meet more pets](docs/demo.gif)

## Two ways to play

Switch modes in Studio, the Windows system tray or the Mac menu bar. TinyTails remembers your choice.

- **Pointer** is the default. Your pet follows the mouse and reacts to clicks, drags and scrolling.
- **Autonomous** lets your pet wander, play and rest while you use your usual pointer. Drag a window back and forth by its title bar to see your pet switch from pushing to pulling. You stay in control of the window.

Cats, foxes, dogs, rabbits and bears each have their own gait. All six superheroes can lend a paw too. Picture stickers only roam.

To see the moves from different angles, select an animal or a superhero, switch to Autonomous mode, open **Settings → Preview window push and pull** and choose **Side**, **Above** or **Below**.

In **Settings**, you can set separate frame rate limits for the desktop pet and the Studio preview. The Windows renderer now uses less GPU time at the same frame rate.

## What your pet does

![In Pointer mode a cat follows the mouse, taps, rolls and naps](docs/reactions.png)

Turn on sound in **Settings** to hear soft clicks, purrs and each animal’s own voice. You can also toss a ball of yarn onto the desktop from the tray or menu bar.

### Toys

![Batting yarn, chasing a wind-up mouse, swatting a feather and hugging a plush fish](docs/toys.png)

Your pet may start playing when you leave the pointer still or after a walk. Pick a toy in **Settings**, or choose **Surprise me** or **Nothing**.

## Eous the Bangboo (macOS only)

At the bottom of the **Styles** list on the left of Studio, choose **Eous**, the Bangboo from *Zenless Zone Zero*, or **Pip**, a little delivery robot. Both follow your pointer and reach out when you click or drag. In Autonomous mode they walk, play and nap. Window pushing and pulling are currently limited to animals and superheroes.

![Eous turns to show the white crosses on the arms, walks with swinging arms, then jumps, taps and stretches alongside a view of the moving bones.](docs/eous.webp)

With Eous selected, drag the preview to rotate the character. The arms hang down and curve out at the tips. Turn to either side to see the full white cross.

- Turn on **Show bones**, then select **Talk** or **Both hands** to watch the spine, ears, arms and scarf bend and spring back. With sound enabled, you'll hear two electronic chirps as Eous jumps up to say “EN-NA!”
- Open **Screen → Preview expressions** to try Rings, Squint, Smile, Closed and Loading.
- Use **Shell** to recolour the jacket and scarf, and **Shape** to adjust body and head size, ear length, leg length and leg thickness.

## 12 classic characters

![The 12 classic characters available on Windows and macOS](docs/characters.png)

## 6 superheroes

![Voltpaw, Emberfox, Frostbun, Bouldor, Duskclaw and Novahound](docs/heroes.png)

Click the middle mouse button in Pointer mode or select **Both paws** in Studio to trigger a hero’s signature move. Turn on **Show bones** to see how the legs, ears, tail and cape move together.

[Watch the heroes in action](https://www.youtube.com/shorts/15-0VEQwVsY)

## Make your own

In Studio, change the colours, markings, face, body and accessories. Give your pet a cape or a superpower, import a picture, use an emoji or click **Surprise me**.

Switch between the [red yarn and golden cat parts themes](docs/make-your-own.png) at the top of the window.

### Adjust legs and paws (macOS only)

All five animals and six heroes on Mac now have rounder legs and bigger paws. Open **Studio → Shape → Legs and paws** to adjust **Leg length** (75%–130%), **Leg thickness** (70%–140%) and **Paw size** (75%–150%) independently. Each slider changes all four legs at once, with a live preview as you drag.

![The same tabby with short legs and big paws, default proportions and long, slim legs. Percentages show leg length, leg thickness and paw size in that order.](docs/limbs-en.png)

Double-click a slider to return it to 100%, or click **Reset** to restore all three defaults. Studio saves these settings with each style and creates a copy the first time you edit a built-in character.

## Your language

TinyTails follows your system language and supports English, 简体中文, Français, 日本語 and Español. Use the [language picker](docs/languages.png) at the top of the window to switch.

To add a language, choose **Create a language…**, translate the text file and import it with **Add a language…**. See the [translation guide](Languages/README.md) to share your work.

## Toggle your pet

| Platform | Shortcut |
| --- | --- |
| Windows | `Ctrl + Alt + Shift + C` |
| macOS | `Control + Option + Command + C` |

You can also switch your pet on or off from the system tray or menu bar. Quitting restores your usual pointer.

## Build it yourself

The `main` branch includes autonomous mode and window interactions. Unzip the [source archive](https://github.com/ChihayaAnonnn/tiny-tails/archive/refs/heads/main.zip) or clone the repository, then run the commands for your platform from the project root.

On first launch, TinyTails imports existing Cat Cursor settings, custom styles, pictures and languages. The originals stay in place.

### Build on Windows

Install the .NET 10 SDK, then run the following command.

```powershell
dotnet run --project windows -c Release
```

<details>
<summary>Single-file builds and developer notes</summary>

Run `dotnet build windows -c Release` first, then generate the icon and package the app.

```powershell
Start-Process 'windows/bin/Release/net10.0-windows/TinyTails.exe' -ArgumentList '--icon', 'windows/cat.ico' -Wait
dotnet publish windows -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o windows/out
```

`windows/out/TinyTails.exe` needs the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0). To bundle the runtime, replace `--self-contained false` with `--self-contained true -p:IncludeNativeLibrariesForSelfExtract=true`.

Settings live in `%APPDATA%\TinyTails`. See the [Windows architecture guide (Chinese)](docs/windows-architecture.md) for mode switching, window interactions, animation and rendering.

</details>

### Build on Mac

Requires macOS 14 or later and Xcode Command Line Tools.

```sh
./build.sh --no-install
open build/TinyTails.app
```

This creates a universal `TinyTails.app` for Apple Silicon and Intel, plus `TinyTails.zip`. Omit `--no-install` to install in `~/Applications`.

Closing Studio leaves your pet running. Click the pet icon in the Mac menu bar to reopen Studio, switch modes or quit TinyTails.

<details>
<summary>Mac source files, tests and media</summary>

| File | What's in it |
|---|---|
| `Pose.swift` | The moves |
| `AnimalRig.swift`, `Rig.swift` | Character registration, rig assembly and projection |
| `Eous.swift`, `EousMotion.swift`, `EousLimbs.swift` | Eous’s skeleton, gait, arm swing and pointer contact |
| `EousFlex.swift`, `EousSpine.swift`, `EousShader.swift` | Joint springs, spine deformation and Metal rendering |
| `Biped.swift`, `Pip.swift`, `PipShader.swift` | Pip’s motion, rig and rendering |
| `Renderer.swift` | The GPU drawing |
| `Follower.swift` | Reactions to the mouse |
| `AutonomousController.swift` | Walking, playing and resting in Autonomous mode |
| `WindowTracker.swift` | Tracking window positions during a drag |
| `Frames.swift` | Frame rate control |
| `Style.swift` | The built-in characters |
| `Powers.swift` | The superheroes' powers |
| `Toys.swift` | The toys, and how they are played with |
| `Play.swift` | The two designs of the settings, and the Mac menu |
| `Lang.swift` | Languages, with one file each in `Languages/` |

Custom styles are saved in `~/Library/Application Support/TinyTails/styles.json`. Launch with `--frame-trace` to write CPU time before submission and available Metal GPU timings to `frames.csv` in the same folder.

Run `./build.sh --test` to rebuild the universal binary and run headless checks in a temporary profile. On a Mac with a desktop, run `./build.sh --no-install` followed by `TINYTAILS_DIR=$(mktemp -d) build/TinyTails.app/Contents/MacOS/TinyTails --logictest` to include menu and audio playback checks.

`promo/` draws the video and pictures, and `promo/sound.py` makes every sound and the music.

</details>

## Credits

[brocketdesign](https://github.com/brocketdesign/cat-cursor) created the original Cat Cursor code and artwork from scratch, inspired by the "Cat cursor" concept by [bitan paul (@bitan_builds)](https://x.com/bitan_builds/status/2136065279038029899).

<details>
<summary>Download the original Cat Cursor (without TinyTails roaming or window interactions)</summary>

[Download for Mac](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor.zip) · [Download for Windows](https://github.com/brocketdesign/cat-cursor/releases/latest/download/Cat-Cursor-Windows.zip) · [Watch the original demo](https://github.com/brocketdesign/cat-cursor/releases/latest/download/cat-cursor-square.mp4)

- **macOS 14 or later** — Unzip the file and drag **Cat Cursor** to Applications. If macOS blocks the first launch, verify the source before choosing **System Settings → Privacy & Security → Open Anyway**.
- **Windows 10 and 11** — Unzip the file and run **Cat Cursor.exe**. If Windows warns that the app is unsigned, verify the source before choosing **More info → Run anyway**.

</details>
