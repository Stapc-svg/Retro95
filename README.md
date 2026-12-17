# Retro95: a 1995-style shell for Windows 11

Retro95 turns Windows 11 back into a mid-90s desktop. It hides the Windows 11
taskbar and puts a classic grey taskbar, Start button and desktop in its
place, along with its own versions of the apps you'd expect from that era.

![Retro95 desktop with the Start menu and Control Panel](docs/shell.png)

It is a separate program from GlassDesk. It lives in this folder and builds on
its own.

## What's included

**Shell**
- Taskbar with a Start button, a button for each open window (left-click to switch,
  right-click for Restore / Minimize / Maximize / Close), a volume icon and a clock
  (hover for the date, double-click for Date/Time)
- Start menu with Programs (your real Start Menu shortcuts, plus *Windows Apps* for
  Store apps), Documents (recent files), Settings, Find, Help, Run and Shut Down
- Desktop with My Computer, My Documents and Recycle Bin icons (the bin shows when
  it's full), plus your real desktop files. You can drag and drop, rename and use the
  right-click menu. Colour, wallpaper and pattern come from Display Properties
- The Windows key, Ctrl+Esc, Win+E and Win+R open Retro95's Start menu, Explorer and
  Run box instead of the Windows 11 ones
- Right-click the taskbar for Cascade, Tile, Minimize All, Task Manager and Properties.
  You can auto-hide the taskbar
- Optional start-up sound and gradient title bars

**Apps** (each opens in its own window with a classic frame)

| App | What it does |
|---|---|
| Windows Explorer | My Computer, folders, Control Panel and the real Recycle Bin. Large/small icon, list and detail views, a folder tree ("Explore"), an address box, cut/copy/paste (works with Windows 11 Explorer too), drag and drop, rename, delete to the Recycle Bin, New folder/shortcut/file, Send To and Properties |
| Notepad | Word wrap, font, find & replace, time/date (F5), print |
| Write | Rich text: fonts, bold/italic/underline, colour, alignment, bullets, pictures, RTF/TXT, print |
| Paint | Pencil, brush, airbrush, fill, text, line, curve, shapes, selection, zoom, flip/rotate/stretch, colour box, undo/redo. Saves BMP/PNG/JPG/GIF and can set the picture as your wallpaper |
| Calculator | Standard calculator with memory, works from the keyboard |
| Mines | Beginner/intermediate/expert/custom boards, question marks and best times |
| Run, Find | Run box with history, Find Files with name, text and date search |
| Display / Taskbar Properties | Background, screen saver, appearance and settings, and taskbar options |

<p>
<img src="docs/paint.png" width="49%" alt="Paint">
<img src="docs/write.png" width="49%" alt="Write">
</p>
<p>
<img src="docs/display.png" width="49%" alt="Display Properties">
<img src="docs/calc.png" width="24%" alt="Calculator">
<img src="docs/mines.png" width="24%" alt="Mines">
</p>

*These screenshots were made on Linux with Mono, so fonts differ a little from Windows.*

## Build

Retro95 needs no SDK. It builds with the C# compiler that ships with Windows (.NET Framework 4):

```bat
cd retro95
build.bat
```

This produces `build\Retro95.exe`. On Linux you can build it with Mono's `mcs` by
running `./build.sh`, and run the self-tests with `tests/run.sh`.

## Run

| Command | What it does |
|---|---|
| `Retro95.exe` | Starts the shell and hides the Windows 11 taskbar |
| `Retro95.exe --app explorer [folder]` | Opens one app without the shell. You can also use `notepad`, `write`, `paint`, `calc`, `mines`, `run`, `find` or `display` |
| `Retro95.exe C:\some\folder` | Opens a folder in Retro95 Explorer |
| `Retro95.exe --restore` | Brings the Windows 11 taskbar back if anything goes wrong |

To start it at sign-in, turn on **Start Retro95 when I sign in to Windows** in *Taskbar Properties*.

### Getting Windows 11 back

- **Start → Shut Down → Return to Windows 11** closes Retro95 and brings the normal
  taskbar back.
- The **◂** arrow left of the volume icon briefly shows the Windows 11 taskbar
  (useful for tray icons).
- If Retro95 crashes, run `Retro95.exe --restore`, or restart *Windows Explorer* from
  Task Manager.

Settings are stored in `%APPDATA%\Retro95\settings.ini`.

## Notes

- Retro95 doesn't change system files. It only hides the Windows 11 taskbar while it runs.
- File operations use Windows' own copy, move and Recycle Bin dialogs.
- Every icon is original pixel art drawn for this project.
- Under Mono on Linux the apps (Explorer, Paint, Write and the others) run, but the shell parts that
  need Windows (taskbar replacement and the keyboard hook) are switched off.
