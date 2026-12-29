# Notes for certification (Partner Center'a aynen yapıştır)

FloatingDock is a packaged WPF desktop app (dock and status capsule). No account or login is needed. The user interface is in Turkish.

First launch: a dialog asks whether FloatingDock may take the place of the Windows taskbar.
- "Evet, yerine geç" = Yes. The taskbar is hidden and the Windows key opens FloatingDock's Start menu.
- "Hayır, kalsın" = No. The taskbar and the Windows key are not changed.
The choice can be changed later (right-click an empty part of the dock, then the settings). When FloatingDock closes, the taskbar is restored. A small second FloatingDock.exe process (--guard) only waits for the main process and restores the taskbar if it was killed.

To exit: right-click an empty part of the dock and choose the exit item.

Launch at Windows sign-in is off by default and uses the packaged startup task.
The app does not update itself when installed from the Store.
The phone features need our separate Android app and are optional. Everything else works without it.
Location: used only if the user turns on automatic weather location. Otherwise the user types a city, or weather stays off.
Webcam: used only if the user turns on "take a photo when someone touches the locked PC" (off by default). Photos stay on the PC.

## runFullTrust için gerekçe (sorulursa)
FloatingDock is an existing Win32/WPF desktop application. It needs runFullTrust to list, activate and preview the windows of other applications, to draw a dock over the desktop, to register global hotkeys, and to restore the Windows taskbar after the user chose to replace it. These functions are not available to apps without full trust.
