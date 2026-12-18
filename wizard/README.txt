FRo Wizard
==========

FRo Wizard runs an FRo playbook (.apbx) — it sets up Windows the FRo way and installs the
FRo apps. It is the FRo front end for the open-source AME Wizard Core (see NOTICE.txt).

How to use it
-------------
1. Put your FRo playbook (FRo_Playbook_Strong_*.apbx or FRo_Playbook_Safe_*.apbx) anywhere.
2. Run FRo-Wizard.exe. It asks for administrator rights (it must, to set up Windows).
3. Click "Open playbook…" and choose the .apbx file.
4. Pick your options on the pages shown (browser, apps, FRo Mods …).
5. Click Run. The window shows the progress and the log, and tells you when it is done.

Notes
-----
* FRo playbooks are packed with a password that AME Wizard does not know, so AME Wizard
  will not open them. FRo Wizard knows it and opens them.
* Read the playbook's own warnings first. FRo Strong makes changes to Windows that cannot
  be undone (it is meant for a fresh install). FRo Safe keeps Windows' protection.
* Everything in this folder must stay together: FRo-Wizard.exe, the AME Wizard Core
  (TrustedUninstaller.CLI.exe and its files), 7z.exe/7z.dll, and the notices.

by F4RIS — runs on AME Wizard Core (c) Ameliorated LLC (MIT)
