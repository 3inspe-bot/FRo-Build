# FRo-Build

The FRo apps by F4RIS, built on GitHub from the original source of each app with the FRo changes.

| FRo app | Replaces in Windows | Built from | License |
|---|---|---|---|
| FRo TManager | Task Manager (Ctrl+Shift+Esc) | [Ray-lea/argus](https://github.com/Ray-lea/argus) | AGPL-3.0 |
| FRo Files, FRo Look | File Explorer windows, Open/Save, archives | [gelenmedya/rustyfiles](https://github.com/gelenmedya/rustyfiles) | MIT |
| FRo Photos | Photos | [d2phap/imageglass](https://github.com/d2phap/imageglass) | GPL-3.0 |
| FRo Notes | Notepad | [0x7c13/notepads](https://github.com/0x7c13/notepads) | MIT |
| FRo Player | Media Player | [huynhsontung/screenbox](https://github.com/huynhsontung/screenbox) | GPL-3.0 |
| FRo Mods | mods for Windows | [ramensoftware/windhawk](https://github.com/ramensoftware/windhawk) | GPL-3.0 |

## How it works

- `patches/` holds the FRo changes to each app, made on the exact upstream commit named in
  `build/FRo-Build.ps1`: FRo names, F4RIS as the maker, black and grey themes.
- `.github/workflows/build.yml` runs on every push here. Each app builds on its own Windows runner
  (`build/FRo-Build.ps1 -App <App>`), and the results are published as a release:
  `FRo-<App>.zip`, `FRo-Installer.zip` and `SHA256SUMS.txt`.
- `installer/FRo-Install.ps1` downloads the latest release and installs the apps in a few
  minutes, with their defaults: the F4RIS playbook runs it. It can also be run by hand, as
  administrator:

  ```
  powershell -ExecutionPolicy Bypass -File FRo-Install.ps1
  powershell -ExecutionPolicy Bypass -File FRo-Install.ps1 -Apps Notes,Player
  ```

## Licenses

Each app keeps its own license and its original copyright notices. The source of every build
is the upstream commit named in `build/FRo-Build.ps1` plus the patch in `patches/`.
FRo Mods also contains parts that Windhawk ships only as binaries (the mod compiler, the mod
hosts and the mod runtime); the build takes them from the official Windhawk 2.0.0-beta.1
installer and renames them.
