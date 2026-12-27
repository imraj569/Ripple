# Ripple · System audio recorder

Record what plays on your PC or phone. **Auto-pause skips long silences** and resumes when the sound returns. Pause a tutorial to take notes, then press play again without touching the recorder.

| Download | Requirements | Audio formats |
| --- | --- | --- |
| **[Windows ZIP](https://github.com/imraj569/Ripple/releases/download/v1.0.0/Ripple-Windows.zip)** · 29.6 KB | Windows 10 or 11, 64-bit · .NET Framework 4.8 | MP3, WAV |
| **[Android APK](https://github.com/imraj569/Ripple/releases/download/v1.0.0/Ripple.apk)** · 59.5 MB | Android 10+ · Debug build | M4A (AAC), WAV |

[Release notes and SHA-256 checksums](https://github.com/imraj569/Ripple/releases/latest) · [Report a bug](https://github.com/imraj569/Ripple/issues/new?title=%5BBug%5D%20&body=Device%20and%20OS%20version%3A%20%0ARipple%20version%20and%20file%20format%3A%20%0ASteps%20to%20reproduce%3A%20%0AExpected%20result%3A%20%0AActual%20result%3A%20%0A) · [Suggest a feature](https://github.com/imraj569/Ripple/issues/new?title=%5BIdea%5D%20&body=What%20are%20you%20trying%20to%20record%3F%0A%0AWhat%20would%20make%20this%20easier%3F%0A)

![Ripple's compact recording controls on Windows](mini.png)

## Try auto-pause in 30 seconds

1. Turn on **Auto-pause** and start recording. Play a short clip you have permission to record.
2. Pause the **player** for five seconds. Keep other apps quiet. Ripple should pause after about two seconds of silence.
3. Resume playback. Ripple should start recording again. Stop and listen to the saved file to check the gap.

If you press **Pause** in Ripple itself, recording stays paused until you press **Resume**. Background music and notification sounds can keep auto-pause from triggering.

## Windows

Extract the ZIP and run **Ripple.exe**. The portable build is unsigned. The [Windows source and build instructions](#build-and-test-on-windows) are included here.

![Ripple on Windows showing the file, format and recording controls](full.png)

1. Connect your headphones or speakers. Click the pencil to set the file name and folder. The default is **Music → Ripple**.
2. Choose **MP3** for smaller files or **WAV** for uncompressed audio. Click **Record**. Drag the title bar to move the always-on-top controls.
3. Click **Stop**, wait for **Saved**, then click the folder button to find the recording in Explorer.

**What gets recorded?** Ripple uses WASAPI loopback to capture the default playback device without opening the microphone. Other apps on that device, including calls and notifications, can be heard too. Close unrelated apps first.

<details>
<summary>Windows audio quality, storage and privacy</summary>

- **MP3** uses the Windows encoder at 64 kbps, about 0.48 MB per minute. Allow space for a temporary WAV and the MP3. If encoding fails, Ripple keeps the WAV.
- **WAV** uses mono 16-bit PCM at 16 kHz. Ripple adds a number to duplicate filenames.
- **Auto-pause** uses a short buffer to help keep the first word after a break. The timer counts audio kept in the file.
- **Local storage** keeps audio in the folder you choose. The Windows app has no cloud uploads or analytics. A separate sync app can still sync that folder. Preferences are stored in `%LOCALAPPDATA%\RippleRecorder`.

</details>

## Android

The APK is a **debug build for testing**. This repository contains the Windows source code. The Android app is distributed here as an APK only.

1. Open **Ripple.apk** on your Android device to install it. Start a short recording in Ripple.
2. Review the audio permission and system sharing prompts. Android requires both for [internal audio capture](https://developer.android.com/media/platform/av-capture).
3. Play audio in an app that allows capture. Stop recording and check **Music → Ripple** for the saved file.

## Getting a silent recording?

| Platform | What to check |
| --- | --- |
| Windows | Make sure sound is playing through the default output. Restart recording after switching devices. Protected or exclusive streams may be unavailable. |
| Android | Keep both apps in the same user profile. Some apps block playback capture. Try a local clip in another player to narrow down the cause. |

[Report a recording problem](https://github.com/imraj569/Ripple/issues/new?title=%5BBug%5D%20&body=Device%20and%20OS%20version%3A%20%0ARipple%20version%20and%20file%20format%3A%20%0ASteps%20to%20reproduce%3A%20%0AExpected%20result%3A%20%0AActual%20result%3A%20%0A) with your device, OS version and steps to reproduce it. Please leave private recordings out of public issues.

## Build and test on Windows

From the source directory containing `Build.ps1`, run these commands in Windows PowerShell on a 64-bit Windows machine with .NET Framework 4.8 and Windows media components.

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

The first command compiles the WPF app into `Ripple.exe`. The second rebuilds it and runs checks using generated audio for silence detection, pause and resume, file naming, WAV headers, downmixing, MP3 encoding and interrupted recordings. The device check needs an active playback endpoint. It initializes WASAPI without reading personal audio.

### Source guide

| File | Purpose |
| --- | --- |
| [Audio.cs](Audio.cs) | WASAPI capture, mono conversion, silence detection and WAV writing |
| [Export.cs](Export.cs) | MP3 conversion through Windows Media Transcoding |
| [Main.cs](Main.cs) and [Ripple.xaml](Ripple.xaml) | Window layout, controls, preferences and recording state |
| [Art.cs](Art.cs) | App icon generator |
| [Check.cs](Check.cs) | Audio and file handling checks |
| [Build.ps1](Build.ps1) | Build and test commands |
