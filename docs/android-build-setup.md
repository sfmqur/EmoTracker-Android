# Android Build Environment Setup

How to set up a Windows machine to build, deploy and debug the EmoTracker Android
app (Avalonia, `net10.0-android`). The desktop build only needs the .NET 10 SDK;
everything below is additional and only required for Android.

## Requirements

| Component | Version | Notes |
|-----------|---------|-------|
| .NET SDK | 10.0.1xx | Same SDK as the desktop build |
| .NET Android workload | 36.x (installed by `dotnet workload install android`) | Targets Android API 36 |
| JDK | 17 (Microsoft Build of OpenJDK) | JDK 8/11/16 will **not** work |
| Android SDK platform | android-36 | |
| Android SDK build-tools | 36.0.0 | |
| Android SDK platform-tools | latest | Provides `adb` |
| Android SDK cmdline-tools | latest | |
| Test device | Android 7.0 (API 24)+ | Physical device over USB recommended |

## 1. Install the JDK

```powershell
winget install --id Microsoft.OpenJDK.17 -e
```

The installer sets the machine-wide `JAVA_HOME` to
`C:\Program Files\Microsoft\jdk-17.<version>-hotspot\`. Restart terminals and
your IDE afterwards so they pick it up. Verify with:

```powershell
$env:JAVA_HOME
```

If `java -version` on your `PATH` reports an older Java, that's fine — the .NET
Android build uses `JAVA_HOME` / its own JDK detection, not `PATH`.

## 2. Install the .NET Android workload

Run from an elevated terminal if the SDK lives in `C:\Program Files\dotnet`:

```powershell
dotnet workload install android
```

## 3. Install the Android SDK components

If you don't have an Android SDK yet, install Android Studio (simplest) or the
standalone command-line tools; the default location is
`%LOCALAPPDATA%\Android\Sdk`. Set `ANDROID_HOME` to that path.

Then let the .NET Android build install exactly the components it needs
(platform, build-tools, platform-tools, cmdline-tools) and accept the licences:

```powershell
dotnet build EmoTracker.Android/EmoTracker.Android.csproj -t:InstallAndroidDependencies `
  -f net10.0-android `
  -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk" `
  -p:AcceptAndroidSDKLicenses=True
```

(Any `net10.0-android` project works for this step; a throwaway
`dotnet new android` project is fine if the EmoTracker Android project doesn't
build yet.)

## 4. Prepare a device

1. On the phone: **Settings → About phone**, tap **Build number** 7 times to
   enable Developer options.
2. **Settings → System → Developer options** → enable **USB debugging**.
3. Connect via USB and accept the *Allow USB debugging?* prompt (tick
   *Always allow from this computer*).
4. Verify:

   ```powershell
   & "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe" devices -l
   ```

   The device must show as `device` (not `unauthorized` or `offline`).

An emulator also works: create an **x86_64** system image (API 34+) in Android
Studio's Device Manager. ARM images are very slow on x64 hosts.

## 5. Build and run

Open **`EmoTracker.Android.sln`** in your IDE. It contains every project plus
`EmoTracker.Android`. `EmoTracker.sln` stays desktop-only so that CI and
desktop-only contributors don't need the Android workload.

```powershell
# Build only
dotnet build EmoTracker.Android/EmoTracker.Android.csproj -f net10.0-android

# Build, install and launch on the connected device
dotnet build EmoTracker.Android/EmoTracker.Android.csproj -f net10.0-android -t:Run

# Release APK (output under bin/Release/net10.0-android/)
dotnet publish EmoTracker.Android/EmoTracker.Android.csproj -f net10.0-android -c Release
```

Useful `adb` commands:

```powershell
adb logcat -s DOTNET mono-rt AndroidRuntime   # .NET / crash output
adb shell wm size; adb shell wm density       # screen size and density
adb uninstall <application id>                # remove the app
```

## App data on the device

The app stores everything in its external app-specific folder. No storage
permission is needed, and the folder is reachable over USB and `adb`:

```
/sdcard/Android/data/com.emotracker.android/files/
├── packs/                      installed game packs (.zip or extracted folders)
├── saves/                      saves; autosave.json is written whenever the app is backgrounded
├── logs/                       emotracker_log<date>.txt
└── application_settings.json
```

To copy packs from a desktop install onto the device:

```powershell
adb push "$env:USERPROFILE\Documents\EmoTracker\packs\<pack>.zip" /sdcard/Android/data/com.emotracker.android/files/packs/
```

Uninstalling the app deletes this folder.

## Versioning

The Android app has its own version, set in `EmoTracker.Android.csproj`:

- `ApplicationDisplayVersion` is the user-visible version name.
- `ApplicationVersion` is the integer version code. Increase it for every APK
  that should install over a previous one.

Pack compatibility checks (a repository's `required_app_version`) use the shared
**tracker core** version from `EmoTracker/Properties/AssemblyInfo.cs`, the same
version the desktop app reports, so packs behave the same on both. The app shows
both, for example `0.1.0 (tracker core 3.0.3.2)`.

## IDE notes

**Rider:** after installing, restart Rider, then check
*Settings → Build, Execution, Deployment → Android* points the SDK at
`%LOCALAPPDATA%\Android\Sdk` and the JDK at the JDK 17 install. The connected
device appears in the run-configuration device selector.

**VS Code:** use the C# Dev Kit plus the .NET MAUI extension (it handles plain
.NET Android projects too) for device selection and debugging, or use the CLI
commands above.

## Known warnings

- `XA0141: ... libSkiaSharp.so does not have a 16 KB page size` — comes from
  SkiaSharp 2.88.x, which Avalonia 11.3 depends on. Harmless on current devices;
  only matters for future Android versions that require 16 KB pages. Resolved
  by moving to SkiaSharp 3.x when Avalonia supports it.

## Reference device

Development so far has been tested on an **AYN Thor** (Android 13, Snapdragon
8 Gen 2), which has two screens: 1920×1080 (landscape) and 1240×1080 (nearly
square), both at density 369. The mobile UI should therefore not assume a tall
portrait phone.
