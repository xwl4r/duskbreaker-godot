# Build, test, export

Needs the .NET 8 SDK and Godot 4.4.1 **.NET**. Below, `godot` is the `Godot_v4.4.1-stable_mono_win64_console.exe` file.

## Build and test

```
dotnet build Duskbreaker.sln
godot --headless --path . --import
godot --headless --path . res://Scenes/Dev/SelfTest.tscn
godot --headless --path . res://Scenes/Dev/Shots.tscn -- modes
```

The self-test covers assets, all 15 languages, the save file, controller input and combat. Its exit code is the number of failures; the messages about a damaged save come from a test that breaks one on purpose. `modes` plays all four modes through to their result screens.

Screenshots go to the folder in `out=`: `godot --path . res://Scenes/Dev/Shots.tscn -- out=C:/temp/shots ui lang=ar`. Other views: `flow`, `fight=0,4,0` (player, foe, arena), `ult=3`, `arenas`, `fighters`. `modes` and `flow` write to the save file; set `APPDATA` to another folder first to keep your own progress.

Fighter balance, AI against AI (about 75 s): `godot --headless --path . res://Scenes/Dev/Balance.tscn`. Set `BALANCE_OFF=7000` for a second set of matches.

## Export once set up

In the editor: *Editor > Manage Export Templates* and install 4.4.1 (.NET). Then *Editor > Editor Settings > Export > Android*:

- Java SDK Path: `C:/Users/aied2/android-build/jdk-21.0.13.1+2`
- Android SDK Path: `C:/Users/aied2/android-build/sdk`
- Debug Keystore: `C:/Users/aied2/.android/debug.keystore`

```
godot --headless --path . --export-release Windows build/windows/Duskbreaker.exe
godot --headless --path . --export-debug Android build/duskbreaker-debug.apk
C:/Users/aied2/android-build/sdk/platform-tools/adb install -r build/duskbreaker-debug.apk
```

Ship the whole `build/windows` folder: the exe needs the `data_*` folder beside it.

**Release APK:** `export_presets.cfg` holds no signing details. Ayed enters the release keystore in the editor's export window, where Godot keeps it in the ignored `.godot/export_credentials.cfg`, or sets `GODOT_ANDROID_KEYSTORE_RELEASE_PATH`, `_USER` and `_PASSWORD` in the terminal.

**Play Store:** the ready-made template targets Android 14 (API 34). A store upload needs an AAB and a newer target: *Project > Install Android Build Template*, then turn on *Use Gradle Build*, choose AAB and set the target SDK. Not done or tested here.

## State

Done: combat, seven fighters and ultimates, four arenas, four modes, progression, settings, audio, 15 languages, controller, touch and keyboard, debug APK and Windows export.

Not tested: a real Android phone, a real DualSense, frame rates above 60, and sound by ear.
