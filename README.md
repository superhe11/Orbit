<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/orbit-dark.svg">
    <img src="docs/orbit-light.svg" width="172" alt="Orbit">
  </picture>
</p>

<p align="center"><strong>Image and document tools for Windows File Explorer</strong></p>

<p align="center">
  <a href="https://github.com/superhe11/Orbit/releases/latest/download/Orbit-Setup-x64.msi"><img src="docs/installer.svg" alt="Download for Windows x64" width="224"></a>&nbsp;
  <a href="https://github.com/superhe11/Orbit/releases/latest/download/Orbit-Portable-x64.zip"><img src="docs/portable.svg" alt="Portable ZIP for Windows x64" width="162"></a>
</p>

![Orbit's radial menu over a skier in the Alps, with WebP selected](docs/cover.webp)

Drag a file in File Explorer, press <kbd>Left Alt</kbd> and drop it on a tool. Orbit saves new files beside the original. Press <kbd>Esc</kbd> to cancel.

### Sign a PDF

Drop a PDF on **Sign**. Draw your signature or import an image, then drag it into place. Drag the corner to resize it. **Use again** places the same signature on another page.

Orbit saves a separate `-signed.pdf`. This adds a visible signature without a digital certificate. It works offline without Word.

### Convert documents

Drop a DOCX on **Format** to save a PDF. Drop a PDF there to get an editable DOCX. Both use Microsoft Word for Windows. Page breaks and tables can shift, and scans may stay as images.

Orbit also accepts DOC, ODT, RTF and TXT. For other files, use the ring to create a ZIP, duplicate the file, copy it or its path, or show it in Explorer.

### Edit an image

Convert to PNG, JPEG, WebP or SVG. Crop, resize, rotate, draw arrows, blur a face or cover sensitive details.

### Remove or replace a background

Choose **Background → Remove** for a transparent PNG, or pick a new color. Orbit processes the image offline.

![The same skier against the mountains, on transparency and on a yellow background](docs/backgrounds.webp)

### Preview JPEG compression

Pick **−20%**, **−40%** or **−60%** to target a smaller file at the same resolution. **Custom** shows the actual file size as you adjust quality. Hold <kbd>Space</kbd> to compare with the original.

<p align="center"><img src="docs/jpeg.webp" width="690" alt="JPEG preview at 80% quality, from 972 KB to 410 KB"></p>

### Getting started

Install the MSI and open **Orbit** from Start, or extract the ZIP and run `Orbit.exe`. Both downloads include .NET and require Windows 10 version 2004 or later (x64).

Click the tray icon to pick a file. Right-click for **Start with Windows** or **Language → Русский**.

<details>
<summary>File limits and compatibility</summary>

- Orbit takes one file at a time. Images must be still and no larger than 64 megapixels. HEIC and AVIF may require Windows codecs.
- Compression only saves a smaller file. If a preset can't reach its target, try **Custom**.
- Re-encoding drops metadata. JPEG fills transparent areas with white. SVG traces up to 96 colors and works best with simple artwork.
- If background removal fails to load, install the [Visual C++ runtime for x64](https://aka.ms/vs/17/release/vc_redist.x64.exe).
- The optional glass effect samples the screen behind the menu in memory.

</details>

---

[Releases](https://github.com/superhe11/Orbit/releases) · [Build from source](BUILDING.md) · [MIT](LICENSE) · [Third-party licenses](THIRD-PARTY.md)
