<p align="center">
  <a href="https://github.com/hevil26/Stook/releases/latest/download/Stook-Setup.exe"><img src="docs/banner.png" width="100%" alt="Stook. 31 PDF tools. No internet. A free app for Windows 11. Your files stay on your PC."></a>
</p>

<p align="center">
  <a href="https://github.com/hevil26/Stook/releases/latest/download/Stook-Setup.exe"><img src="docs/download.png" width="360" alt="Download for Windows"></a>
</p>

<p align="center">
  <b>Free</b> &nbsp;·&nbsp; 8 MB &nbsp;·&nbsp; Windows 11 &nbsp;·&nbsp; No account &nbsp;·&nbsp; No administrator needed
</p>

<p align="center">
  <a href="#what-you-can-do">What you can do</a> &nbsp;·&nbsp;
  <a href="#all-31-tools">All 31 tools</a> &nbsp;·&nbsp;
  <a href="#install-it">Install it</a> &nbsp;·&nbsp;
  <a href="#private-by-design">Privacy</a> &nbsp;·&nbsp;
  <a href="#build-it-yourself">Build it yourself</a>
</p>

<br>

Most PDF websites ask you to upload your file first. Stook does the same jobs on your own PC, so your bank statement, contract or ID never goes to anyone else's computer.

<p align="center">
  <img src="docs/first.png" width="100%" alt="Stook's first page. All 31 tools are on one screen, in eight groups.">
</p>

## What you can do

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/black.png" width="100%" alt="A sample bank statement with the name, account, phone and address covered by black boxes.">
      <p><b>Black out private lines.</b> Drag over a name or number. The words underneath are removed from the new file, not just covered.</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/sign.png" width="100%" alt="A letter with a hand-drawn signature being placed above the name.">
      <p><b>Sign without printing.</b> Draw your signature, type it or use a photo of it, then drag it into place.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/compare.png" width="100%" alt="Two versions of an agreement side by side, with the five changed parts marked.">
      <p><b>See what changed.</b> Open two versions side by side. Stook marks every word that is different.</p>
    </td>
    <td width="50%" valign="top">
      <img src="docs/order.png" width="100%" alt="Eight colourful pages of a travel plan being put in a new order.">
      <p><b>Put pages in order.</b> Drag pages around, turn them, take some out, or join several PDFs into one.</p>
    </td>
  </tr>
</table>

## All 31 tools

| Group | Tools |
| --- | --- |
| **Organise** | Merge, split, remove pages, extract pages, reorder pages, rotate pages |
| **Shrink and fix** | Compress, repair, flatten |
| **Convert to PDF** | Word, Excel and PowerPoint files, pictures, saved web pages |
| **Convert from PDF** | Word, Excel, PowerPoint, pictures, plain text |
| **Read** | Read and select text, make a scanned PDF searchable |
| **Edit** | Add text or pictures, page numbers, watermark, crop, fill in a form, title and author |
| **Protect and sign** | Lock with a password, unlock, black out, sign, digital certificate |
| **Compare** | See which words changed between two PDFs |

## Pick a look

<p align="center">
  <img src="docs/looks.png" width="100%" alt="Stook's eleven looks: a colour mix, colour blocks, sticky notes, harvest sun, paper people, night menu, painted tiles, old console, pinboard, newspaper and metro map.">
</p>

Every look has the same tools in the same groups. Change it in Settings whenever you like.

## Private by design

- **Stook makes no internet requests.** It has no account, no adverts and no tracking.
- **Your originals stay as they are.** Every tool saves a new file, unless you turn that protection off in Settings.
- **You can check it.** All of Stook's own code is here.

One tool needs Microsoft Office: turning Word, Excel and PowerPoint files into PDFs. Office may go online by itself, as it does whenever you open it. Everything else works without Office.

## Install it

1. **[Download Stook-Setup.exe](https://github.com/hevil26/Stook/releases/latest/download/Stook-Setup.exe)** and open it.
2. Choose a folder and press **Set up**. Stook opens when it is done.

<details>
<summary><b>Windows says it doesn't know the publisher</b></summary>

<br>

The setup file is not signed, because signing costs money every year. If Windows shows a blue box, first check that you downloaded the file from this page. You can also compare its checksum with the one on the [release page](https://github.com/hevil26/Stook/releases/latest):

```powershell
Get-FileHash "$HOME\Downloads\Stook-Setup.exe"
```

If the two match, choose **More info**, then **Run anyway**. If you would rather not, [build it yourself](#build-it-yourself).

</details>

<details>
<summary><b>Update or remove Stook</b></summary>

<br>

**Update:** quit Stook from its icon near the clock, then run the newer setup with the same folder. Your settings are kept.

**Remove:** in Settings, under "Open PDFs with Stook", press **Stop using Stook for PDFs** or **Take Stook off the list** if either one shows. Quit Stook from its icon near the clock, then delete its folder and the desktop icon.

</details>

<details>
<summary><b>What it needs</b></summary>

<br>

- Windows 11. Other versions are not tested.
- Windows' own English text reader, to make scanned pages searchable. English Windows has it already.
- Microsoft Office, only to turn Word, Excel and PowerPoint files into PDFs.

</details>

## Good to know

- After blacking something out, open the new file and check it before you send it.
- A blacked-out page becomes a picture, so its words can't be selected any more.
- PDF to Excel takes tables only. PDF to PowerPoint makes each page a picture.
- Drawings and charts are left out of Word files, and complicated pages may move around a little.

<details>
<summary><b>More known limits</b></summary>

<br>

- Tables without lines between rows can run together when they hold only words.
- Arabic and Hebrew tables keep their columns in left-to-right order.
- A Word file that prints its own file name shows a temporary name in the PDF.
- Files attached to a PDF are not carried into the new one by merge, split, extract and black out.
- After removing, extracting, splitting or blacking out pages, the new PDF has no reading tags for screen readers.

</details>

## Build it yourself

Nothing has to be installed. The scripts use the C# compiler that is part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This makes `dist\Stook\Stook.exe`. For the one-file setup, run `setup.ps1` the same way.

Using Claude? Open this folder and ask it to install Stook. [CLAUDE.md](CLAUDE.md) tells it how.

<details>
<summary><b>Run the tests</b></summary>

<br>

They need Python and no packages.

```powershell
powershell -ExecutionPolicy Bypass -File test/server.ps1
python -X utf8 test/check.py
```

Then run `check4.py`, `check5.py`, `check6.py`, `check7.py` and `check8.py` the same way, in that order.

</details>

## Help and ideas

- Something doesn't work? [Report a fault](https://github.com/hevil26/Stook/issues/new/choose). Please don't attach private PDFs.
- Want to change something? Read [CONTRIBUTING.md](.github/CONTRIBUTING.md).
- Found a security problem? Read [SECURITY.md](.github/SECURITY.md) first.
- Curious what is new? See the [list of changes](docs/CHANGELOG.md).

## Licence

Stook's own code is under the [MIT licence](LICENSE). It is built with [PDFium](https://pdfium.googlesource.com/pdfium/), [qpdf](https://github.com/qpdf/qpdf) and Microsoft WebView2. Those parts and the fonts have their own licences, in [licences](licences), and [parts/README.md](parts/README.md) says where each part came from.

This software is based in part on the work of the Independent JPEG Group. Portions of this software are copyright © The FreeType Project (www.freetype.org). All rights reserved.

<br>

<p align="center">
  <a href="https://github.com/hevil26/Stook/releases/latest/download/Stook-Setup.exe"><img src="docs/download.png" width="300" alt="Download for Windows"></a>
</p>
