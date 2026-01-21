# OfflineForge

A simple console tool that helps you make your .NET web project **fully offline** by finding and downloading external CDN resources.

## What it does

- Scans your project files (.cshtml, .razor, .html, .js, .css, .cs, etc.)
- Detects external links to popular CDNs (jsDelivr, cdnjs, Google, BootstrapCDN, Font Awesome, etc.)
- Lists all found external URLs
- Optionally downloads them into an `OfflineForge_Downloads` folder
- Creates a report file with locations of each reference

## Supported file types

- .cshtml
- .razor
- .html
- .js
- .css
- .cs
- .json
- .csproj
- .config

## How to use

1. Clone or download this repository
2. Build the project (`dotnet build` or open in Visual Studio)
3. Run the executable inside your target project folder:

```bash
OfflineForge.exe
# or
dotnet run