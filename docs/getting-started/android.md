# Android app

English | [简体中文](android.zh-CN.md)

The app in `android/` runs the whole server on an Android phone: one APK with the server, the .NET runtime and the
resource cache, no Termux and no root. It needs Android 10 or later. The server is the same build as on the desktop
and supports the same client version.

## Getting the APK

The [Android workflow](../../.github/workflows/android.yml) builds it for every push to `main`, for version tags and
for branches named `android/…`. Open the run on the Actions page and download the artifact:

| Artifact | For |
|---|---|
| `March7thHoney-android-arm64-v8a` | Phones and tablets |
| `March7thHoney-android-x86_64` | Emulators on a PC |

GitHub wraps the artifact in a ZIP file; unpack it and install the APK inside. The APK contains the `Resource.bin`
of the latest release, because the repository does not contain one.

## Using it

1. Tap **Start**. The first start after an installation or an update unpacks the server, which takes a while.
2. Once the status is **Running**, the console line at the bottom takes the same commands as a desktop console, for
   example `account create <name> <email> <password>`. Touch and hold a console line to copy it; the first start
   prints the admin key for the **Admin page**.
3. Tap **Stop** before you turn the phone off. The server saves the database and exits. **Force stop**, which
   replaces the button meanwhile, ends the server without saving.

The server keeps running with the app in the background and shows a notification. It also keeps the processor awake,
which uses the battery, until you stop it. Some manufacturers end background apps regardless; exempt the app from
battery optimisation if the server disappears.

## Files and settings

**Server files** opens the server's folder in the system file manager. Stop the server before you change anything.

- `Config.json` holds the settings; the first start creates it. By default the server sends clients to `127.0.0.1`,
  so only a client on the same phone can enter the game. For other devices in the network, set `PublicAddress` under
  both `HttpServer` and `GameServer` to the address of the phone.
- `Config/Resource.bin` is the resource cache. Replace it to use another one.
- `Config/Database/` holds the accounts. Copy it elsewhere for a backup; uninstalling the app deletes it unless you
  choose to keep the data.

An update of the app replaces the files the package contains, including `Config/Custom/` and `Config/Resource.bin`,
and keeps `Config.json` and `Config/Database/`.

## How it works

Android executes files only from the folder in which it installs an app's native libraries. The app therefore ships a
small launcher, `libmarch7th.so`, that loads the .NET host from the unpacked files. The server targets .NET 10, whose
CoreCLR does not support Android's C library, so the app carries the .NET 11 runtime (`linux-bionic`) and the server
rolls forward to it. ICU is not available to it, so the runtime works in the globalisation-invariant mode.

The APK is signed with `android/signing.keystore`, which is public: it only keeps the signature the same between
builds, so that an update installs over the existing app. It does not prove who built an APK. Install APKs only from
a source you trust.

## Building it yourself

On Linux with the .NET SDK, JDK 17, Gradle 8.14, the Android SDK (platform 36) and an NDK in `ANDROID_NDK_HOME`:

```bash
python3 android/build-payload.py --abi arm64-v8a --resource Config/Resource.bin
cd android
gradle assembleRelease -Pabi=arm64-v8a
```

The APK is written to `android/build/outputs/apk/release/`. Without `--resource` the app contains no resource cache
and the server cannot start until you add one through **Server files**.

`python3 android/smoke-test.py <apk>` installs an APK on the connected device or emulator and goes through starting,
commands, background operation, stopping and restarting. CI does this with the `x86_64` APK on an Android 15
emulator. It does not cover a game client or the `arm64-v8a` APK.
