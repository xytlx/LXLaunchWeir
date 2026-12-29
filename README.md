# LXLaunchWeir

**0.1.1**  Updated window colors. Your files and saved preferences keep their existing format.


[English](README.md) · [简体中文](README.zh-CN.md)

Add trusted portable apps to your own Windows Start menu. Preview names and icons together, resolve collisions and review the full paths before anything is written. Check for broken targets later or undo an individual shortcut.

![Four newly created shortcuts in the English interface](docs/preview.png)

## Get started

1. Use **LXLaunchWeir-Windows-x64.zip** from the release assets. Windows x64 with .NET Framework 4.8 or later is required. The archive includes the executable, license and quick start. The executable is unsigned.
2. Extract the ZIP to a local folder and double-click **LXLaunchWeir.exe** as your regular user. No setup wizard, account or admin rights are needed. If Windows warns about the file, verify its source and compare its SHA-256 with the release checksums before deciding whether to proceed.
3. Unpack each portable application into a permanent folder. In **Add shortcuts**, select **Choose EXE files**. You can select several files and use **Add files** for more folders.
4. Use **Show paths** to distinguish apps with similar names. Edit any conflicting shortcut names. Select **Review changes**, check each full path and choose **Create shortcuts**. Cancel to return to the list.
5. Look in Start or search for the shortcut name. Windows indexing may take a moment. The preview shows your selection, independent of Windows sorting and pinning.

Use **English** or **简体中文** at the top right. First launch defaults to English, even on a Chinese system. Your last selection stays on this computer. The native Windows file dialogs may use the system language.

## Check and undo

Open **My shortcuts** and select **Check again**. The tool only tracks its own records.

| Status | What to do |
| --- | --- |
| Available | The saved path still points to a supported executable. |
| Target missing | Reconnect the drive or check permissions. If the file moved, undo the old shortcut and add the new file. |
| Protected | The link changed, was replaced or could not be verified. Inspect it manually. |
| Link missing | The shortcut was already removed or moved. Check Start before adding another. |

**Undo** asks for confirmation and removes one matching shortcut and its record. It leaves the target program in place. **Export report** saves a UTF-8 text snapshot of the displayed names and statuses without paths. Choose a new local filename ending in `.txt`.

## Scope and privacy

- Only pick EXE files from sources you trust. The app checks paths and executable headers. It does not verify publishers, scan for malware, launch targets, register apps, manage installers or scan directories for programs.
- Use ordinary local drive-letter paths shorter than 260 characters. Network locations, redirected or linked path components, device paths and EXE paths containing a percent sign are rejected. Supported targets are x86 and x64 desktop or console executables. A generic icon appears if an icon cannot be read.
- Keep shortcut names within 96 characters. Use valid Windows filenames without a trailing dot, surrounding spaces or a `.lnk` suffix. Creation uses your account's Programs folder. An existing file is never replaced. A late conflict can leave a partially completed batch. Review skipped items separately.
- The app rereads each selected file before creation. A later status check verifies availability at the recorded path. It cannot certify a replacement EXE. Avoid reusing drive letters for untrusted media.
- There is no telemetry. Language and user-protected creation records, including target paths, live in `%LOCALAPPDATA%\LXLaunchWeir`. Windows shortcuts contain the target paths. Keep exported names private if needed.
- To update, close the app and replace the executable. To remove it, undo any unwanted links first, then delete the app. Deleting the local records removes the ability to undo remaining links through the app.

## Build and verify

From the extracted source directory, use 64-bit Windows PowerShell 5.1 on Windows with .NET Framework 4.8 or later.

```powershell
powershell.exe -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File .\tests\verify.ps1 -Exe .\bin\LXLaunchWeir.exe
```

See the [test guide](docs/testing.md), [release notes](CHANGELOG.md), [license](LICENSE) and [rights statement](RIGHTS.md).
