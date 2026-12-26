# Testing LXLaunchWeir 0.1.0

The build uses the 64-bit .NET Framework compiler, PowerShell 5.1 and installed WPF assemblies. No package restore is needed. Use a Windows desktop session that permits private desktops, a local NTFS temporary folder with junction support, and the standard Windows Shell components.

## Rebuild and run

From the source root, run these commands in a 64-bit Windows shell.

```powershell
powershell.exe -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -NonInteractive -STA -ExecutionPolicy Bypass -File .\tests\verify.ps1 -Exe .\bin\LXLaunchWeir.exe
```

Pass a different path after `-Exe` to check a released binary. An optional `-Screens` directory receives three client-area PNGs. Use an empty folder. A nonzero exit code indicates a failed assertion, build or environment requirement.

## Isolation and coverage

The verifier hashes a temporary copy of the specified EXE and compiles a separate STA host against it. The host loads the supplied assembly, creates its real WPF window on a private Windows desktop, drives buttons through automation peers and renders the content with WPF. File choices and save destinations are injected. Both menu and data directories are temporary. The verifier does not switch desktops, use the clipboard or run the fixture programs. Each fixture has its own marker if launched unexpectedly.

- Inspect original fixture icons, executable headers and names. Reject junk, alternate streams, device and network paths, a directory junction and invalid names.
- Confirm batches and inspect the resulting Shell Link through a second Windows interface. Check working directory, target and empty arguments. Include duplicates, an existing link, changes since preview and a late collision.
- Move a directory and probe an unmounted drive letter without changing drive mappings. Keep modified, hidden, replaced, missing and unverified shortcuts protected. Exercise storage failure, corrupt receipts, cancellation and undo.
- Start under a Chinese UI culture with no preference. Switch both ways, preserve an edited name, reopen settings, and exercise invalid and unwritable preferences. Inspect the initial view, Chinese review, result, help, minimum window, long Unicode name and button accessibility names.
- Read back English and Chinese text reports. Check that paths stay out and existing reports are unchanged.

## Limits

Verified on Windows 11 x64 build 22631 with .NET Framework 4.8.1 and Windows PowerShell 5.1. The test uses a disposable reversible record codec in place of the current user's Windows data protection keys. It exercises the creation record logic without accessing a personal key store. Native dialogs, production profile paths, live Start indexing, actual drive reassignment and screen reader output are outside this automated test. Other Windows versions and macOS have not been tested.
