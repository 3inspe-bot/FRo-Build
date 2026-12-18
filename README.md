# FRo-Build

The FRo apps by F4RIS, built on GitHub from the original source of each app with the FRo changes.

| FRo app | Replaces in Windows | Built from | License |
|---|---|---|---|
| FRo TManager | Task Manager (Ctrl+Shift+Esc) | [Ray-lea/argus](https://github.com/Ray-lea/argus) | AGPL-3.0 |
| FRo Files, FRo Look | File Explorer windows, Open/Save, archives; screen snip (Win+Shift+S); Settings → Apps and cleanup (remove apps, clean temporary files) | [gelenmedya/rustyfiles](https://github.com/gelenmedya/rustyfiles) | MIT |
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

## Updates (FRo Update, a program of its own)

**FRo Update** (`FRo-Update.exe`, on every release of the
[releases page](https://github.com/3inspe-bot/FRo-Build/releases), from `installer/lib/FRo-Update.cs`)
updates the FRo apps on a PC to the newest FRo build, so that each app stays FRo. It is not installed
with the apps, and no app updates itself or has an update button: their originals' own updaters, which
would install Argus, rustyfiles, ImageGlass or Windhawk over the FRo app, are off. Download it, run it
when you want to update (FRo Strong as well), and it never runs by itself.

Opened, it does it all by itself, with nothing to choose: it finds the newest FRo build (`build-N` or
`test-N`), updates every installed FRo app that has a newer one with FRo Install of that build, checks
each one, and closes by itself when all is well (otherwise it stays open with what went wrong). FRo
Install keeps the build it installed per app in `HKLM\SOFTWARE\FRo\Apps`. New builds are made only
when asked (a push here, or Actions > Build FRo apps > Run workflow): there is no nightly build. A push
that changes only `installer/` (or "installer" by hand) does not build the apps again: it takes them from
the newest build that has all six, with the new FRo Install and FRo Update, in about two minutes.

بالعربي: التحديث صار برنامج خارجي **FRo-Update.exe** تحمله من صفحة الريليس وتشغله وقت ما تبي.
يدور على آخر نسخة ويحدّث كل شي لحاله ويتأكد ويقفل، بدون ما تختار شي. ما فيه زر تحديث داخل البرامج، ولا بيلد ليلي: البيلد الجديد يصير بس لما تطلبه،
وإذا التعديل في installer بس، ياخذ التطبيقات من آخر بيلد بدقيقتين بدال ما يبنيها من جديد.

## Updating to the newest code of the originals

1. **Actions › Build FRo apps › Run workflow**, with *latest*. Each app's newest code is
   taken, the FRo changes are put on it (`build/FRo-Rebrand.ps1`) and it is built.
2. The result is a **test release** (`test-<n>`, a pre-release): the playbook does not
   install it. Its notes say, for each app, how many new commits it has, where the
   original and FRo changed the same lines, and which new texts got FRo names.
3. Try it (`FRo-Install.ps1 -From` a folder with its zips, or download them by hand).
4. **Actions › Publish FRo test build › Run workflow**: it becomes the latest release,
   and the playbook installs it from then on.

How the FRo changes are put on new code: the patch goes on the commit it was made on,
then the original's newest commit is merged in. Where both changed the same lines, the
original's new lines are taken and the FRo names put in them with `rebrand/<App>.json`
(made from the patches by `tools/gen-rules.py`). New lines of the original get the FRo
names too: language texts, and file and module names in code (argus.exe, rustyfiles_dialog).
A name the patch left on purpose is in an old line, and stays.

### بالعربي

1. ادخل **Actions** ثم **Build FRo apps** ثم **Run workflow** واختر *latest*.
2. يطلع **إصدار تجريبي** (test) ما يوصل للناس، وفيه تقرير لكل برنامج.
3. جربه في الـ VM.
4. إذا تمام: **Actions** ثم **Publish FRo test build** ثم **Run workflow**، ويصير هو اللي يثبته الـ playbook.

## Licenses

Each app keeps its own license and its original copyright notices. The source of every build
is the upstream commit named in `build/FRo-Build.ps1` plus the patch in `patches/`.
FRo Mods also contains parts that Windhawk ships only as binaries (the mod compiler, the mod
hosts and the mod runtime); the build takes them from the official Windhawk 2.0.0-beta.1
installer and renames them.
