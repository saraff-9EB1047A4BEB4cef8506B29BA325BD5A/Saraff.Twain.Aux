# Sample TIFF JPEG codec plugin

External codec for `Saraff.Twain.Aux` implementing standard TIFF JPEG compression with
[BitMiracle.LibTiff.NET](https://www.nuget.org/packages/BitMiracle.LibTiff.NET).

- `JpegTiffCodec` implements `Saraff.Tiff.Core.ITiffCompressionCodec`.
- Supports 8-bit grayscale and 8-bit RGB chunky MemXfer pages.
- Produces standard `TiffCompression.JPEG` strips with `JPEGTablesMode.NONE`
  (self-contained JPEG strips).
- Does not require rebuilding the host executable.

Build:

```powershell
dotnet build .\samples\Saraff.Twain.Aux.Sample.CodecPlugin\Saraff.Twain.Aux.Sample.CodecPlugin.csproj -c Release
```

Copy to the host plugin directory:

```powershell
$plugins = ".\samples\Saraff.Twain.Aux.Sample.Host\bin\Debug\net48\plugins"
New-Item -ItemType Directory -Force $plugins | Out-Null
Copy-Item .\samples\Saraff.Twain.Aux.Sample.CodecPlugin\bin\Debug\net48\Saraff.Twain.Aux.Sample.CodecPlugin.dll $plugins
Copy-Item .\samples\Saraff.Twain.Aux.Sample.CodecPlugin\bin\Debug\net48\BitMiracle.LibTiff.NET.dll $plugins
```

Run a scan with JPEG compression:

```powershell
dotnet run --project .\samples\Saraff.Twain.Aux.Sample.Client -- `
  .\samples\Saraff.Twain.Aux.Sample.Host\bin\Debug\net48\Saraff.Twain.Aux.Sample.Host.exe `
  --scan --no-ui --mode memtiff --compression JPEG --output C:\temp\jpeg-plugin.tif
```

The host reports `JPEG` in `HostInfo.TiffCompressions`; the client opens the resulting
TIFF with GDI+ (`Image.FromStream`).

License: this sample is LGPL-3.0-or-later like the rest of Saraff.Twain.Aux.
BitMiracle.LibTiff.NET is distributed under its own LibTiff license; see its package.
