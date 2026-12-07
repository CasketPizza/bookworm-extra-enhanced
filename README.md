<p align="center">
  <img alt="Bookworm Enhanced logo" src="./logo.png" width="350"/>
</p>

# Bookworm Extra Enhanced

An Android-focused fork of [Bookworm Enhanced](https://github.com/aidrum/bookworm-enhanced)
by aidrum and TheAwesomeBlue.

## Download

**[Download the signed Android APK](../../releases/latest/download/Bookworm-Extra-Enhanced-android.apk)**
for Android 6.0 or later (armv7, arm64, and x64). The fork installs alongside
Bookworm Enhanced and has separate saves. See the [fork releases](../../releases)
for changes and the [upstream releases](https://github.com/aidrum/bookworm-enhanced/releases)
for the original project's builds on other platforms.

## What's new in this fork

- **Fullscreen** on Android hides the system bars. Turn it off to keep the
  status and navigation bars visible in curtain red, with the game fitted
  between them.
- **Word Game List** in More Options uses an English, Scrabble-style
  vocabulary. **Expanded Definitions** is independent and uses Open English
  WordNet and Webster's, with meanings for inflections rather than entries
  such as “plural of …”. Turn either option off to use the original data.
- Music buffering runs on the game thread to avoid an audio queue race.

See the [dictionary sources and build instructions](Bookworm/Content/dict/README.md).
To build the Android project from source, use `dotnet build Bookworm.Android -c Release`
with the stable .NET 10 Android workload and Android SDK 36 installed. The
.NET 10 RC 2 Android workload has a [native crypto bug](https://github.com/dotnet/android/issues/10579)
that can crash multi-architecture release builds.

## About the upstream project

Bookworm Enhanced is a Bookworm iOS decompilation ported to MonoGame, available for Android, iOS, Windows, macOS and Linux. It features the entire original game in English, plus a new Spanish translation based on the PC version. Also includes landscape support for a completely modernized PC Bookworm experience!

This project is intended for both PC and mobile, although most UIs are made with phones in mind (except the landscape gameplay mode).

## How was this made?

Using [Peggle Enhanced's](https://github.com/aidrum/peggle-enhanced) SexyAppFramework, which used [PlantsVsZombies.NET](https://github.com/Mewnojs/PlantsVsZombies.NET) by Mewnojs and [Bejeweled Plus](https://github.com/ariidesu/BejeweledPlus) by ariidesu as a base. The Objective C iOS code was decompiled with Ghidra, migrated to C# and fixed/expanded from there. This is a fully native port, there are no weird emulation layers here. Please note that the code is not as readable as Peggle's, I might fix that soon.

While it was vibecoded, it has been tested properly and all modes should be playable. Please let us know if you encounter any bugs or inconsistencies.

## Why was this made?

This was made due to the Bookworm iOS release never having released on Android, but it has been enhanced to be a nice experience on computers too. This version also has ultrawide support on both landscape and portrait.

Also check out the sibling project: [Peggle Enhanced](https://github.com/aidrum/peggle-enhanced/)!

## Keyboard/Gamepad Controls

### UI

| Action | Keyboard | Controller |
|---|---|---|
| Move/Scroll | WASD/Arrows | Left Stick/D-Pad |
| Switch tabs | Q/E | LB/RB/LT/RT |
| Select | Enter/Space | A |
| Move | WASD/Arrows | Left Stick/D-Pad |
| Back | Escape | B |

### In-game

| Action | Keyboard | Controller |
|---|---|---|
| Move Selector | WASD/Arrows | Left Stick/D-Pad |
| Select letter | Space/Enter | A |
| Deselect word | X | Y |
| Deselect last letter | None | B |
| Scramble | Z | X |
| Back to menu | Escape | Start |

## FAQ

- **Will this get any more updates?**

  If we think of cool stuff to add, likely. If we have to fix bugs, definitely.

- **Will any other PopCap Games get the same treatment?**

We already did Peggle, we'll probably not do more. Most other PopCap Games already have great ways to play them on modern mobile devices. Check More Games in-game to see some of them!
  
- **What devices are supported?**

  Any Android device with an armv7, arm64 or x64 processor running Android 6.0 or later.

- **What devices was this tested on?**

  - Redmi Note 13 Pro 5G (Android 13): Great performance with high resolution (iPad Retina) texture settings.
  - Huawei MediaPad T3 10 (Android 7): Great performance with medium resolution (iPhone Retina/iPad) texture settings.
  - Samsung Galaxy J2 Prime (Android 6): Great performance with medium resolution (iPhone Retina/iPad) texture settings.

- **Dynamic music??**

  Maybe in the future, but unlikely. If it does get added, it will be a setting due to performance concerns on lower end devices.

- **Was AI used to generate graphics or music?**

  Nope. AI was purely used for the game code. Graphical edits, app icon remakes and music additions were all done manually. This readme was written by hand too.

- **Why was AI used for the code?**

  We do not have the time or resources needed to do a full analysis of the iOS code manually. We playtested it for a while, even comparing it with real hardware to ensure the game was working right/accurately. (Compared to iPad 3 and iPhone 4S)
