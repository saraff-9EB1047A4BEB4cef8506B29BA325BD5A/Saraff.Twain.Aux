# Hardware and service testing

## x86 TWAIN 1.x / 2.x regression

`Saraff.Twain` defaults to TWAIN 1.x in a 32-bit process (`IsTwain2Enable == false`). In that mode `Twain32.SetDefaultSource()` uses `DG_CONTROL / DAT_IDENTITY / MSG_SET`, which TWAIN 1.x rejects with `DG DAT MSG out of expected sequence`. The source itself is usable: open the default source with `OpenDataSource()` instead, or use `SelectSource()` (UI).

Run the dedicated x86 probe:

```powershell
.\scripts\test-x86-twain-modes.ps1
```

Expected output:

```
===== x86 IsTwain2Enable=False =====
  IsTwain2Supported=False Sources=1
  SetDefaultSource: expected TWAIN 1.x limitation: DG DAT MSG out of expected sequence.
  Acquire returned; ImageCount=1
===== x86 IsTwain2Enable=True =====
  IsTwain2Supported=True Sources=1
  SetDefaultSource: OK
  Acquire returned; ImageCount=1
X86 TWAIN MODES: PASS
```

The probe verifies both x86 modes with the real DSM. It uses `ShowUI=false` and requires an installed TWAIN source (the virtual `Saraff Screen DS` works).

## Actual local validation (Saraff Screen DS)

The x64 host was validated against the virtual `Saraff Screen DS`:

- Native BMP: 1920x1080, 24 bpp, 6,220,854 bytes; image opens correctly.
- Memory transfer: assembled BMP, same 1920x1080 result.
- File transfer: host wrote the file, client read/deleted it; result 1920x1080.
- MemFile is not supported by this source (`Data parameter out of range` when setting `IXferMech`).
- x86 TWAIN 1.x/2.x acquisition is verified by the probe above.

## MemoryTiff checklist

MemoryTiff uses TwSX.Memory with host-side TIFF assembly:

- SetupMemXfer: the client creates a named pipe and returns NativeSink; host validates Compression=None and chunky layout.
- MemXfer: the host accumulates chunks; no chunk data is sent to the client.
- XferDone: host assembles TIFF (Saraff.Tiff 2.1.0), writes it to the pipe and calls OnMemTiffCompleted; client materializes the image.
- AcquireCompleted: in MemoryMultipageTiff the host finalizes one multi-page TIFF, asks the client to start reading, writes it to the pipe and calls OnMemTiffCompleted; in single-page mode it is only the end of the acquisition.

The host can compress the output TIFF with built-in Saraff.Tiff codecs (NONE, PACKBITS, LZW, ADOBE_DEFLATE, DEFLATE) or external codec plugins. Source MemXfer chunks must still be uncompressed and chunky (8/16/24/32/48/64 bpp). Compressed and planar sources must use the standard chunked Memory mode.

## Codec plugins

External codecs implement Saraff.Tiff.Core.ITiffCompressionCodec. Copy plugin DLLs to the plugins directory next to the host executable (or set HostOptions.CodecPluginDirectory). They are registered in Saraff.IoC, resolved with constructor injection and appear in HostInfo.TiffCompressions without rebuilding the host. See CodecPluginLoaderTests/Saraff.Twain.Aux.TestCodecPlugin for a diagnostic sample and samples/Saraff.Twain.Aux.Sample.CodecPlugin for a standard JPEG codec built on BitMiracle.LibTiff.NET.

## File system / camera checklist

`DAT_FILESYSTEM` is optional and is usually exposed by camera or file-backed sources, not by
flatbed scanners. With a suitable source open:

```powershell
dotnet run --project .\samples\Saraff.Twain.Aux.Sample.Client -- --cameras --source 0 .\artifacts\hosts
```

Verify:

- `IsFileSystemSupportedAsync` returns `true` only after `OpenDataSourceAsync`.
- `ChangeFileSystemDirectoryAsync("/")` returns the canonical directory name.
- `GetFileSystemCamerasAsync` lists camera entries; `GetFileSystemEntriesAsync` closes the browse context.
- `GetFirstFileAsync`/`GetNextFileAsync` walk entries and return `null` at the end; `CloseFileSystemContextAsync` is idempotent.
- `GetFileSystemInfoAsync()` without a path works only while a browse context is active.
- Closing the data source or starting an acquisition clears a leaked browse context.
- A scanner source returns `IsSupported=false` without failing other operations.

## Scanner checklist

Build the hosts first:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-hosts.ps1
dotnet build .\samples\Saraff.Twain.Aux.Sample.Client\Saraff.Twain.Aux.Sample.Client.csproj
```

List sources:

```powershell
dotnet run --project .\samples\Saraff.Twain.Aux.Sample.Client -- --list .\artifacts\hosts
```

Scan each mode (use `--no-ui` for automatic feeding where the driver supports it):

```powershell
.\scripts\test-scanner.ps1 -Mode native -Format bmp -Output C:\temp\scan-native.bmp
.\scripts\test-scanner.ps1 -Mode native -Format tiff -Output C:\temp\scan-native.tif
.\scripts\test-scanner.ps1 -Mode memory -Output C:\temp\scan-memory.bmp
.\scripts\test-scanner.ps1 -Mode memtiff -Output C:\temp\scan-memtiff.tif
.\scripts\test-scanner.ps1 -Mode memtiff -Compression LZW -Output C:\temp\scan-lzw.tif
.\scripts\test-scanner.ps1 -Mode memtiff -Compression DEFLATE -Output C:\temp\scan-deflate.tif
.\scripts\test-scanner.ps1 -Mode multipagetiff -Compression LZW -Output C:\temp\scan-multipage-lzw.tif
.\scripts\test-scanner.ps1 -Mode multipagetiff -Output C:\temp\scan-multipage.tif
.\scripts\test-scanner.ps1 -Mode memfile -Output C:\temp\scan-memfile.bin
.\scripts\test-scanner.ps1 -Mode file -Output C:\temp\scan-file.bin
```

Verify:

- Native BMP/TIFF is not truncated and opens in an image viewer; image dimensions match `XferDone` info.
- Memory chunks assemble correctly, including 8 bpp palette if the source exposes one.
- MemFile produces a readable file and the client deletes it on session dispose.
- File transfer writes inside the client session directory, the client reads it, and deletes it when `DeleteTransferredFiles` is true.
- Multi-page: `AcquireCompleted` image count > 1 and each result is usable.
- `ShowUI=true` displays the DSM UI on the interactive desktop; `CancelAcquireAsync` cancels a non-modal/automatic transfer at the next event.
- Native pipe ACL works when the client and host are different users (see below).
- `SetPalette`/`ResetPalette` works for palette sources.
- `ExtImageInfo` values are present for a source that supports them.

## Service / impersonation checklist

The service probe runs as SYSTEM in a scheduled task and starts the host as the interactive user through `CreateProcessAsUser`.

Run from an **elevated** PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\test-service-impersonation.ps1
```

Expected result file content:

```
OK protocol=2.4 bitness=x64 userSid=S-1-5-21-... dsmOpen=False
```

`userSid` must be the interactive user's SID, not `S-1-5-18` (SYSTEM). The probe only performs a handshake/state request; add a scan to the probe for full service UI validation.

Notes:

- The host executable and its dependencies must be readable/executable by both SYSTEM and the interactive user.
- The transfer directory is created by the client and gets a DACL for the client and host SIDs.
- The named-pipe server gets a DACL for the client and host SIDs.
- The impersonation transport uses standard `STARTUPINFO` handle inheritance; parent pipe ends are non-inheritable. A future hardening step is a `STARTUPINFOEX` handle list.
- Real scanner validation still requires physical hardware; CI only covers fake-engine/protocol tests.
