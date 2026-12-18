# Keep Teams Online

A lightweight standalone Windows application that keeps Microsoft Teams showing as **Available / Online** using minimal simulated mouse movements.

## Features
- **Simple standalone UI** with **Start** and **Stop** buttons and a live status indicator (`Keeping teams online` while active).
- **Mini mouse movements**: Uses Win32 `SendInput` (`MOUSEEVENTF_MOVE`) every 15 seconds to alternate `+2` / `-2` pixels, resetting Windows' idle timer (`GetLastInputInfo`) without drifting the cursor.
- **Sleep prevention**: Calls `SetThreadExecutionState` while running to prevent display/system sleep.
- **Auto-stop on real mouse movement**: Uses a low-level mouse hook (`WH_MOUSE_LL`) to ignore its own injected movements and stop immediately when physical mouse movement is detected.

## Run
Run `KeepTeamsOnline.exe` directly on Windows (requires .NET Framework 4.x, built into Windows 10/11).

## Build from Source
```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /optimize+ /out:KeepTeamsOnline.exe Program.cs /reference:System.Windows.Forms.dll /reference:System.Drawing.dll
```
