# Helping with Stook

Thank you for helping.

## Report a fault

Open a [new issue](https://github.com/hevil26/Stook/issues/new/choose) and choose the fault form. Say what you did, what happened and what should have happened.

Never attach a private PDF. If a file is needed to show the fault, make a harmless one that shows it too.

For a security fault, do not open an issue. See [SECURITY.md](SECURITY.md).

## Build

You need Windows 11. The C# compiler is part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This makes `dist\Stook\Stook.exe`.

## Test

You need Python and no packages. Build the test server, then run the engine checks in this order:

```powershell
powershell -ExecutionPolicy Bypass -File test/server.ps1
python -X utf8 test/check.py
python -X utf8 test/check4.py
python -X utf8 test/check5.py
python -X utf8 test/check6.py
python -X utf8 test/check7.py
python -X utf8 test/check8.py
```

For the screen checks (run `check.py` first, as it makes the samples):

1. Copy `test\ui_check.js` into `ui`.
2. Start the test server: `test\out\Server.exe <full path of ui> <full path of an empty folder> 8124`
3. Open `http://127.0.0.1:8124` in a browser and keep the page in view.
4. In the browser console, load `ui_check.js`, then run `await uiCheck('<full path of test\t>')`. Double each `\` in the path.
5. Delete the copy in `ui`.

## Rules for changes

- Nothing goes online. The app makes no internet requests.
- Originals stay safe. A tool writes a new file, unless the person turned that protection off in Settings.
- C# 5 only: no `$"..."`, `?.`, `nameof` or `out var`.
- A new source file goes in the list in `tools/files.ps1`.
- `ui/homes.js`, `ui/themes.css` and `ui/fonts` are made by `tools/build_ui.py`. Do not edit them by hand.
- Words in the app are plain and short.

## Send a change

1. Fork the repository and make a branch.
2. Make one change at a time and keep it small.
3. Run the checks.
4. Open a pull request. Say what you changed, why, and how you tested it.
