# Parts

These go into the app's `bin` folder unchanged.

| File | What it does | Taken from | SHA-256 |
| --- | --- | --- | --- |
| `pdfium.dll` | Shows pages, reads and searches text | PyPI `pypdfium2` 5.16.1, `win_amd64` wheel | `8ce04d95762c702e1ca4ad22dc32cb3fbc196db80d77dfc9b5682059cb127eaa` |
| `qpdf30.dll` | Writes every new PDF | PyPI `pikepdf` 10.20.1, `cp312 win_amd64` wheel, renamed from `qpdf30-….dll` | `14d6fde0ac512b14bb11e00ca67f92966c9404096af4b6aa1993a7c44992bd30` |
| `Microsoft.Web.WebView2.Core.dll` | Shows the screens | PyPI `pywebview` 6.2.1 | `8219a3135436c147f8eb02fb831e99596103eebc18b6d7b794ca93f4c67018a2` |
| `Microsoft.Web.WebView2.WinForms.dll` | Shows the screens | PyPI `pywebview` 6.2.1 | `c48f8d729dc531288d2c53a6241effe7922ed1b947850b2442008a945c098c48` |
| `WebView2Loader.dll` | Shows the screens | PyPI `pywebview` 6.2.1, `win-x64` | `eb5335edeaa6f2122c044e82aab2351dc8c9b4e0fe5e578c71922fb61be285e7` |
| `msvcp140-59d325227321d52b9a523ea401ce6787.dll` | Microsoft C++ runtime. `qpdf30.dll` asks for it by this exact name | Windows `System32\msvcp140.dll` 14.51.36247.0, signed by Microsoft, renamed | `7c26614e1d733892c2deac7e245ce115504b1d80592dd0a01b08e3e5a55f89ca` |
| `vcruntime140.dll` | Microsoft C++ runtime, needed by `qpdf30.dll` | Windows `System32`, 14.51.36247.0, signed by Microsoft | `d1f4225df2cd877dbf130d5668a021dce3f94118455ff5ec952061c30afc9ce7` |
| `vcruntime140_1.dll` | Microsoft C++ runtime, needed by `qpdf30.dll` | Windows `System32`, 14.51.36247.0, signed by Microsoft | `a7146c08f89fe5b04541ab507cdb59ff7b44534d4ba3c668a426c6450a03434e` |

`pdfium.dll` needs nothing extra. `qpdf30.dll` needs the three Microsoft C++ files above; without the first one, every tool that saves a file fails. The screens use WebView2, which is part of Windows 11.
