# 🎧 WhatYouHear - Smart System Audio Recorder

**WhatYouHear** is a lightweight, professional loopback audio recorder built with WPF and C# (.NET 6). Its standout feature is the **Auto Silence Detection**, which makes it incredibly useful for automating the recording of system audio streams, such as web-based Text-to-Speech (FreeTTS, Edge TTS, Google Translate) or any scenario where you need auto-segmented audio clips without manual intervention.

---

## ✨ Key Features

- 🎯 **WASAPI Loopback Capture:** Records raw, high-fidelity audio directly from your speakers. No background microphone noise, and no need to install Virtual Audio Cables.
- 🤖 **Auto Mode (Silence Detection):**
  - Actively monitors the system audio in the background.
  - Automatically begins recording the exact moment audio playback is detected.
  - Automatically stops, encodes, and saves the file when playback ends (after ~1.5 seconds of silence), then instantly returns to a listening state for the next segment.
- 📂 **Smart Directory Saving:** Just pick a destination folder, and the application will auto-generate timestamps for each file (e.g., `ThuAm_yyyyMMdd_HHmmss.mp3`). Ideal for batch processing multiple text-to-speech phrases.
- 🎵 **Native MP3 Encoding:** Utilizes NAudio's `MediaFoundationEncoder` to output clean, highly-compatible MP3 files instantly, leveraging Windows native codecs.
- 🎨 **Minimalist Dark Theme:** A sleek, user-friendly UI that displays real-time recording status and duration.

## 🛠️ Tech Stack

- **Framework:** .NET 6 (WPF) - Windows Presentation Foundation
- **Audio Library:** `NAudio` (v2.3.0)
- **Core Capture:** `WasapiLoopbackCapture` API
- **Audio Encoding:** `MediaFoundationEncoder` (Windows Native Codec)

## 🚀 How to Use

### 1. Manual Recording
1. Click the `[...]` button to select your desired output folder.
2. Click **Bắt đầu thu âm** (Start Recording). The app will record everything playing on your system.
3. Click **Dừng thu âm** (Stop Recording). The `.mp3` file will be generated in your selected folder. Click the status text to instantly open the destination folder.

### 2. Auto Recording (Silence Detection)
*(Perfect for recording web-based Text-to-Speech engines)*
1. Check the box `[x] Chế độ Auto` (Auto Mode).
2. Click **Bắt đầu Auto Mai Phục** (Start Listening).
3. Switch to your browser (or any audio app) and play the audio/TTS.
4. The application will automatically detect the sound, start recording, and then stop/save the file automatically once the audio is finished. This loop will continue until you manually stop the Auto Mode.

## 📥 Installation & Development

1. Clone this repository.
2. Open `WhatYouHear.sln` with **Visual Studio**.
3. Restore NuGet packages (NAudio will be downloaded automatically).
4. Press `F5` to build and run the project.

---
*Developed to streamline workflows involving AI Voice and web-based Text-To-Speech systems.*
