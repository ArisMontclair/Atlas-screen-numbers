# Atlas-screen-numbers

Puts a screen number (S1, S2, ...) in the bottom-right corner of every monitor on
Windows. The labels sit on the desktop: behind every window, never intercepting
clicks, and visible when you press Show Desktop.

One small C# program, no dependencies beyond .NET Framework 4 (Windows'
built-in `csc.exe`).

## Build

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe ^
  /out:ScreenNumbers.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll ScreenNumbers.cs
```

`/target:winexe` matters: a console exe gets a visible Windows Terminal window.

## Run

```
ScreenNumbers.exe
```

It reads `screens.spec` next to the exe: one line of
`label,x,y,w,h` entries separated by `;`, in virtual-screen coordinates.

```
S1,-690,-1050,1680,1002;S2,990,-1050,1680,1002;S3,0,0,1920,1032;S4,1920,0,1920,1032
```

Start it at logon with a Scheduled Task (At logon, run as the interactive user).

## How it stays behind the windows

- A borderless form covers the whole virtual desktop, drawn once through
  `UpdateLayeredWindow` (per-pixel alpha), click-through
  (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`).
- The desktop window (the one that owns `SHELLDLL_DefView`) is set as the form's
  **owner** via `SetWindowLongPtr(hwnd, GWLP_HWNDPARENT, desktop)`. An owned window
  always sits directly above its owner and below every normal window, so when Show
  Desktop lifts the desktop the labels come with it, instantly and without any
  timer or topmost switching.
- `SetWindowPos(..., HWND_BOTTOM, vx, vy, ...)` keeps it at the bottom; the window
  is positioned at the virtual desktop origin, which can be negative.
- The form ignores `WM_ERASEBKGND` so the layered surface is never cleared.

## Things that do not work

- `TransparencyKey` anti-aliases text against the key colour (magenta fringe).
- Parenting the form *as a child* of the desktop window only paints the primary
  monitor, and `WS_CHILD` breaks painting altogether.
- A layered child window does not render.

## Licence

MIT
