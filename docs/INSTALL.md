# Installing the pre-release ZIP

This is an **unsigned pre-release** for Windows 11 (x64). Nothing has to be installed first.

## Extract and launch

1. Optional but recommended: check the download. In PowerShell, compare the result with the value in
   `SHA256SUMS.txt`:
   `Get-FileHash .\WindowsDynamicIsland-1.0.0-rc.1-win-x64.zip -Algorithm SHA256`
2. Extract the whole zip to a folder you can write to, for example `%LOCALAPPDATA%\Programs\WindowsDynamicIsland`.
   Do not run it from inside the zip.
3. Run `Island.App.exe`. Move the pointer to the top centre of the screen, or press `Ctrl+Alt+I`, to
   open the island. Settings and Quit are on the tray icon.

## Windows SmartScreen

The files are not signed, so Windows may show **"Windows protected your PC"**. Choose **More info**,
then **Run anyway**, only if you got the zip from a source you trust and the checksum matches. Some
managed PCs block unsigned apps entirely.

## Limitations

- **Windows notifications are not shown.** Reading them needs package identity, which this zip does
  not have. The rest of the island works without it.
- No installer and no automatic updates. To update, quit the island and replace the folder.

## Remove

1. In Settings, turn **Launch when Windows starts** off if you turned it on, then quit from the tray.
2. Delete the folder you extracted.
3. To also delete your settings, clipboard history and shelf list, delete
   `%LOCALAPPDATA%\WindowsDynamicIsland`. Screenshots and recordings are in your Pictures and Videos
   folders (or `Island Captures` in your user folder), and are yours to keep or delete.
