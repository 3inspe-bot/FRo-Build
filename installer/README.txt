FRo Install, by F4RIS
=====================

Installs the FRo apps from the latest build of https://github.com/3inspe-bot/FRo-Build
and puts them in place of the Windows programs they replace:

  FRo TManager  Task Manager (Ctrl+Shift+Esc, taskmgr)
  FRo Files     File Explorer windows, Win+E, Open/Save, archives
  FRo Photos    pictures
  FRo Notes     text files, notepad.exe
  FRo Player    video and music, wmplayer.exe
  FRo Mods      mods for Windows
  FRo Start     the Start menu (a mod of FRo Mods; look and theme in its settings there)

Run as administrator:

  powershell -ExecutionPolicy Bypass -File FRo-Install.ps1
  powershell -ExecutionPolicy Bypass -File FRo-Install.ps1 -Apps Notes,Player

Needs internet (about 400 MB). An app that does not install is tried again at the
next sign-in. Log: C:\FRo\logs

Remove FRo Photos or FRo Mods in Settings > Apps. FRo Files, FRo TManager, FRo Notes
and FRo Player are removed there too.
