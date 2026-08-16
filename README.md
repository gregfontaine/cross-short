# CrossShort

A minimal TextExpander-style text expander for Windows. Type a shortcut like
`.intro` in any app (Chrome, Word, Notepad…) and it is instantly replaced by
the full text you associated with it.

## How it works

- **CrossShort/** — a C# (.NET 8) tray app. It installs a low-level keyboard
  hook, watches what you type, and when the tail of your typing matches a
  shortcut it sends backspaces + the replacement text via `SendInput`.
- **snippets.json** — your shortcuts, a flat JSON object:

```json
{
  ".intro": "Hi, my name is Gregory Fontaine...",
  ".sig": "Best regards,\nGregory Fontaine"
}
```

The app reloads the file automatically whenever you save it.

## Install on a new Windows PC (no .NET needed)

1. Install [Git for Windows](https://git-scm.com/download/win) if missing.
2. Clone the repo:
   ```
   git clone https://github.com/gregfontaine/cross-short.git C:\Users\<you>\cross-short
   ```
3. Double-click `publish\CrossShort.exe`. A tray icon appears (bottom-right,
   possibly behind the `^` overflow arrow).
4. Right-click the icon → **Start with Windows**.

Windows SmartScreen may warn on first launch (unsigned exe): click
"More info" → "Run anyway".

Snippets are read from `snippets.json` at the repo root. Use **Sync with
GitHub** in the tray menu to push/pull snippet changes between PCs.

## Build from source

```
dotnet build CrossShort/CrossShort.csproj -c Release     # dev build
dotnet publish CrossShort/CrossShort.csproj -c Release   # single exe → publish/
```

The tray menu offers:

- **Pause expansion** — temporarily disable
- **Edit snippets…** — open snippets.json in your editor
- **Reload snippets** — force a reload
- **Sync with GitHub** — commit/pull/push snippets.json via your git credentials
- **Start with Windows** — toggle autostart (HKCU Run key)

## Notes / limitations

- Expansion triggers the moment the shortcut is fully typed — no trailing
  space needed. Avoid shortcuts that are prefixes of things you normally type
  (the leading `.` convention handles this well).
- Newlines in snippets are sent as real Enter key presses — in chat apps where
  Enter sends the message, prefer single-line snippets.
- Ctrl/Alt keyboard shortcuts are ignored; AltGr characters (é, @, …) work.
- Android support (browser extension or custom keyboard) is planned; the
  snippets.json in this repo is the shared source of truth for it.
