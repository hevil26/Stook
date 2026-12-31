# Stook, for Claude and other helpers

An offline PDF app for Windows 11: C# with a web view for the screens. PDFium shows and reads pages, qpdf writes every new file.

## If someone asks you to install it

1. Tell them what will be added: one folder of about 18 MB, and a desktop icon if they want one. Ask where it should go.
2. Build it: `powershell -ExecutionPolicy Bypass -File build.ps1 -To <folder inside this one>`. It uses the C# compiler that is part of Windows, so nothing is downloaded.
3. Copy the finished folder to the place they chose. If they want a desktop icon, make a shortcut there to `Stook.exe`. Then open `Stook.exe`.

## Rules for changes

- Nothing goes online. The app makes no internet requests.
- Every tool writes a new file. The original stays as it is unless the person turned that protection off in Settings.
- The compiler knows C# 5 only: no `$"..."`, `?.`, `nameof` or `out var`.
- A new source file goes in the list in `tools/files.ps1`.
- `ui/homes.js`, `ui/themes.css` and `ui/fonts` are made by `tools/build_ui.py` from `design/theme-source.html`. Change the source, then run `python -X utf8 tools/build_ui.py design/theme-source.html <folder with the @fontsource packages>`. Those font packages are not in this repository. The finished files are, so a normal build does not need them.
- Words in the app are plain and short.

## Where things are

| Path | What it is |
| --- | --- |
| `src/Engine.cs` | Opens, draws, searches and writes PDFs |
| `src/Api.cs` | Everything the screens can ask for, plus settings and file names |
| `src/Make.cs`, `src/Pictures.cs` | Lock, unlock, repair, flatten, compress, pictures |
| `src/Layout.cs`, `src/Convert.cs` | PDF to Word, Excel, PowerPoint and text |
| `src/Office.cs` | Office files and saved web pages to PDF |
| `src/Stamp.cs`, `src/Fields.cs` | Adding things to pages, black out, crop, forms, certificate |
| `src/Scan.cs` | Searchable scans, and comparing |
| `src/Shell.cs` | The window: file boxes, tray, one copy at a time |
| `src/Setup.cs`, `setup.ps1` | The one-file setup |
| `ui/` | The screens |
| `test/` | Checks. Build `test/server.ps1`, then run the `check*.py` files in order |
