# Building Orbit

Use PowerShell on Windows x64 with the .NET 10 SDK.

```powershell
./scripts/model.ps1
dotnet restore --locked-mode
dotnet build -c Release --no-restore
```

The first command downloads the IS-Net model (179 MB) and verifies its SHA-256 checksum. Subsequent builds reuse the local file.

## Release packages

```powershell
dotnet tool install --global wix --version 4.0.6
./scripts/release.ps1
```

The script publishes the self-contained app, runs the checks, then writes the MSI, portable ZIP and SHA256SUMS.txt to `artifacts/`. Pass `-Photo .\portrait.jpg` to include additional checks with a portrait.

With desktop Word installed, run `Orbit.exe --check-word <new-directory>` to test document conversion and verify editable text after a PDF round trip.
