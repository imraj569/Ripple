# Ripple

A compact, always-on-top recorder for Windows system audio. Capture a lesson or demo, skip long silences, and save a local MP3 or WAV without opening the microphone.

![Ripple recording in compact mode](mini.png)

## Get started

1. Open **Releases** on this repository and download **Ripple-Windows.zip**. Extract it and run **Ripple.exe**. This is an unsigned portable build for 64-bit Windows 10 and 11 with .NET Framework 4.8.
2. Connect the speakers or headphones you want to use. Click the pencil to choose a folder and filename. The default is **Music → Ripple**.
3. Choose **MP3** for smaller files or **WAV** for uncompressed audio. Click **Record** and start playback. Drag the title bar to position the compact controls.
4. Use **Pause** and **Resume** for manual control. Click **Stop** and wait for **Saved**. The folder button selects your recording in Explorer.

![Ripple file and recording controls](full.png)

## What gets recorded?

Ripple uses Windows WASAPI loopback on your default playback device. All applications playing through that device can be heard, including notifications and calls. Close unrelated audio apps before recording. Only record audio you have permission to capture.

- **Auto-pause** waits for sound and pauses after about two seconds of silence. A short audio buffer helps retain the beginning of the next word. Background music can keep recording active.
- **Manual pause** stays active until you click Resume. The timer counts audio kept in the file.
- **MP3** uses the Windows media encoder at 64 kbps, about 0.48 MB per minute. During export, allow room for both a temporary WAV and the MP3. If encoding fails, Ripple keeps the WAV.
- **WAV** uses mono 16-bit PCM at 16 kHz. Existing names get numbered suffixes.
- **Privacy**. Audio stays in your chosen folder. Ripple has no cloud uploads or analytics. Folder, format and auto-pause preferences are stored in `%LOCALAPPDATA%\RippleRecorder`. A separate sync app can still sync your folder.

If the meter stays empty, check the default output device and try a short sample. Restart recording after changing devices. Protected or exclusive audio streams may be unavailable.

## Build and test

From the source directory containing `Build.ps1`, run these commands in Windows PowerShell on a 64-bit Windows machine with .NET Framework 4.8 and Windows media components.

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

The first command compiles the WPF app into `Ripple.exe`. The second rebuilds it and runs checks using generated audio for silence detection, pause and resume, file naming, WAV headers, downmixing, MP3 encoding and interrupted recordings. The device check needs an active playback endpoint. It initializes WASAPI without reading personal audio.

## Source guide

| File | Purpose |
| --- | --- |
| Audio.cs | WASAPI capture, mono conversion, silence detection and WAV writing |
| Export.cs | MP3 conversion through Windows Media Transcoding |
| Main.cs and Ripple.xaml | Window layout, controls, preferences and recording state |
| Art.cs | App icon generator |
| Check.cs | Audio and file handling checks |
| Build.ps1 | Build and test commands |
