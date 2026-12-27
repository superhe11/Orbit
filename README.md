# Orbit

Drag an image in File Explorer, press **Left Alt** and drop it on a tool. Orbit saves the edited copy next to the original.

[Windows x64 installer](https://github.com/superhe11/Orbit/releases/latest/download/Orbit-Setup-x64.msi) · [Portable ZIP](https://github.com/superhe11/Orbit/releases/latest/download/Orbit-Portable-x64.zip)

<img src="docs/orbit.png" width="360" alt="Orbit's format menu with PNG, JPG, WebP and SVG">

Open Orbit from Start or extract the ZIP and run `Orbit.exe`. Click the tray icon to pick a file. Right-click it for **Start with Windows** and **Language → Русский**.

- **Compress** targets a 20%, 40% or 60% reduction at the original resolution. **Custom** previews the JPEG and its file size. Hold Space to compare. Orbit skips results that would increase the file size.
- **Background** removes or replaces the background on your PC. The model comes with Orbit.
- Crop, resize, rotate, draw, blur or cover details. Export to PNG, JPEG, WebP or SVG. SVG traces up to 96 colors and works best with simple artwork.

<details>
<summary>File limits and compatibility</summary>

Orbit takes one still image at a time, up to 64 megapixels. Re-encoding drops metadata. JPEG fills transparent areas with white. HEIC and AVIF may require Windows codecs.

If background removal fails to load, install the [Visual C++ runtime for x64](https://aka.ms/vs/17/release/vc_redist.x64.exe). The optional glass effect samples the screen behind the menu in memory.

</details>

[Build from source](BUILDING.md) · [MIT](LICENSE) · [Third-party licenses](THIRD-PARTY.md)
