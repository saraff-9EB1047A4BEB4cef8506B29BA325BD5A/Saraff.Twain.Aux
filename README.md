# Saraff.Twain.Aux 2.1

Out-of-process bridge for [Saraff.Twain.NET](https://www.nuget.org/packages/Saraff.Twain) based on **StreamJsonRpc**, **Saraff.IoC** and **Saraff.Twain 1.1.0**.

A small `Host` executable owns the real `Twain32` object on a dedicated STA thread and exposes it to any client process over stdin/stdout JSON-RPC. This avoids TWAIN/DSM problems inside 64-bit, service, IIS or web processes.

## Status

Implemented:

- JSON-RPC 2.0 transport (`LengthHeaderMessageHandler` + `SystemTextJsonFormatter`), protocol handshake and version checks.
- Host/client sessions with `Saraff.IoC` 2.0.0; `AuxServiceSite` bridges `Twain32.Site` to the container.
- Dedicated STA dispatcher with WinForms message pump and nested pumping for callbacks.
- Native transfer over a named pipe (client-created server, ACL by user SID, BMP `bfSize` framing, TIFF EOF), automatic image materialization and memory fallback.
- Memory transfer chunks (JSON/base64), assembler for uncompressed BMP and compressed/`MemFile` payloads, palette from the TWAIN capability, configurable limits.
- File transfer with a client session directory, DACL for the client/host SIDs, path policy, cleanup and automatic file read/delete.
- Custom `BmpImageHandler`/`TiffImageHandler` for `IStreamProvider`/`IImageHandler` extension points.
- `SetPalette`/`ResetPalette`, `ShowUI`, `ParentWindowDto` (`Host`/`Desktop`/`Handle`).
- Extended image info (`ExtImageInfo`) and a best-effort `CancelAcquireAsync`.
- TWAIN `DG_CONTROL / DAT_FILESYSTEM` access: camera enumeration, directory changes, entry browsing and file-system info.
- Async-first client API and obsolete `TwainAuxClientSync` facade.
- Interactive-user host launch (`CreateProcessAsUser`) for services/non-interactive processes.
- `ITwainHost`/`ITwainClientCallbacks` wire contracts and fake-engine tests.

Validated locally against the virtual Saraff Screen DS: native BMP, memory, MemoryTiff (NONE/LZW/DEFLATE), MemoryMultipageTiff and file transfers (1920x1080, 24 bpp). MemFile is unsupported by that source. Multi-page TIFF and external codec plugins are covered by tests. x86 TWAIN 1.x/2.x acquisition is verified by scripts/test-x86-twain-modes.ps1. File-system/camera calls are covered by the in-memory protocol tests; validation against a real `DAT_FILESYSTEM` source remains. Physical scanner multi-page, real cross-user ACL, palette/UI validation remain.

## Requirements

- Windows.
- .NET Framework 4.8 or .NET 8 (`net8.0-windows`).
- Saraff.Twain 1.1.0, Saraff.IoC 2.0.0, Saraff.Tiff 2.1.0.
- Host and client must use the same `Saraff.Twain.Aux.Contracts` protocol version.

### Saraff.Twain assembly update

`Saraff.Twain` is strong-named. Version `1.1.0` ships assembly version `1.1.0.0` (the `1.0.34` package used `1.0.33.756`). Replace host deployment folders wholesale with the matching `Saraff.Twain.dll`; do not mix the new Aux/host binaries with an older Saraff.Twain assembly. net48 consumers must regenerate binding redirects for `1.1.0.0`.

### net48 and Saraff.IoC

Saraff.IoC 2.0.0 ships a legacy `net40` asset, which NuGet selects for `net48` by default. That asset does not support the new registration/scopes API. The package ships `buildTransitive/Saraff.Twain.Aux.targets`, which injects the netstandard2.0 Saraff.IoC assembly for `net48` consumers. A normal `PackageReference Include="Saraff.Twain.Aux"` works; the source projects use the same workaround.

If a `Saraff.IoC` 2.0.0 assembly is also installed in the GAC, the GAC copy can shadow the netstandard2.0 asset. The `net48` host uses the synchronous `ServiceContainer.Dispose()` path to remain compatible with that case.

## Projects

| Project | Purpose |
|---|---|
| `src/Saraff.Twain.Aux.Contracts` | Wire DTOs, `ITwainHost`, `ITwainClientCallbacks`, protocol version, STJ defaults |
| `src/Saraff.Twain.Aux` | Client, host endpoint, transports, DI composition, STA dispatcher, transfers |
| `tests/Saraff.Twain.Aux.Tests` | Protocol, DI, transfer, conversion and file-policy tests |
| `samples/Saraff.Twain.Aux.Sample.Host` | Minimal net48 host executable |
| `samples/Saraff.Twain.Aux.Sample.Client` | Client handshake/info sample |

## Host

```csharp
using Saraff.Twain.Aux.Host;

[STAThread]
private static void Main()
{
    TwainAuxHost.RunAsync(new HostOptions
    {
        TwainPackageVersion = "1.1.0"
    }).GetAwaiter().GetResult();
}
```

`TwainAuxHost.RunAsync` creates the root `ServiceContainer`, the STA dispatcher, the real `Twain32`, registers `IStreamProvider`/`IImageHandler`, starts the JSON-RPC endpoint and sets `Twain32.Site` through `AuxServiceSite`.

## Client

```csharp
await using var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
{
    HostPath = @"C:\path\to\Saraff.Twain.Aux.Sample.Host.exe",
    ConnectTimeout = TimeSpan.FromSeconds(15),
    NativeFormat = NativeImageFormat.Bmp
});

client.TransferCompleted += (_, result) =>
{
    // result.Image / result.Data / result.FilePath / result.Error
};

await client.OpenDsmAsync();
var sources = await client.GetSourcesAsync();
await client.Host.SetDefaultSourceAsync(new SetSourceRequest { Index = 0 }, default);
await client.OpenDataSourceAsync();
await client.AcquireAsync(new AcquireRequest
{
    Mode = TransferMode.Native,
    ShowUI = true,
    Transfer = new TransferOptions { NativeFormat = NativeImageFormat.Bmp }
});
```

`TwainAuxClient.LastTransfer` contains the automatically assembled result. `TwainAuxClient.Sync` is a blocking compatibility facade (`[Obsolete]`).

`Host.SetDefaultSourceAsync` selects the identity that the following `OpenDataSourceAsync`
opens: the host assigns `Twain32.SourceIndex` and then best-effort updates the DSM default.
Numeric capability names such as `"36866"` are accepted for vendor capabilities; an
untyped numeric capability value is sent as TWAIN `TWTY_INT32`.

`StaDispatcher` re-installs its `WindowsFormsSynchronizationContext` before every work item.
The DirectX DS captures `SynchronizationContext.Current` in `OnEnableDS` and uses it to post
preview frames back to the TWAIN thread. `Application.Run` inside `Twain32.Acquire` can
restore a null context after a snapshot acquisition; without the re-install, a following
Video acquisition posts frames from the DirectShow thread and fails with
"TWAIN operations must be performed on the same thread".

## Service / impersonation

`TwainAuxClientOptions.LaunchMode` controls host launch:

- `Auto` (default): interactive session -> current user; session 0/service -> interactive desktop user via `CreateProcessAsUser` (`winsta0\default`, WTS/explorer token).
- `CurrentUser`: always launch as the current process user.
- `InteractiveUser`: force the interactive user (useful for testing from a console).

`FallbackToCurrentUser` is `false` by default: a service should fail clearly rather than start a host in session 0 where TWAIN UI cannot appear. Set it to `true` only for non-UI scenarios.

The impersonation transport fixes the classic parent/child pipe-inheritance problem: parent pipe ends are non-inheritable and only child ends are passed to `CreateProcessAsUser`. The host is started on `winsta0\default` with `STARTF_USESTDHANDLES`.

## Host bitness

TWAIN drivers are bitness-specific. Build both host variants:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-hosts.ps1
```

Then point `TwainAuxClientOptions.HostPath` to the `artifacts\hosts` directory; the client selects `x64` or `x86` by process bitness (or set an explicit executable path). `HostExecutableName` controls the executable name inside the architecture directory.

## Transfer modes

- **Native**: client creates a `NamedPipeServerStream` during `XferDone`; host writes BMP/TIFF through `IStreamProvider`; client reads BMP by `bfSize` (or TIFF to EOF) and materializes `Image`.
- **Memory**: `SetupMemXfer`/`MemXfer` chunks over JSON (`byte[]` as base64); client assembles BMP or concatenates compressed/`MemFile` data; limits are configurable.
- **MemoryTiff**: TWAIN uses `TwSX.Memory`; the host collects uncompressed chunky chunks, assembles TIFF (`Saraff.Tiff 2.1.0`) and sends it through a named pipe negotiated in `SetupMemXfer`. The client finalizes the result at `XferDone`; `AcquireCompleted` is the end of the whole acquisition. One TIFF per image in the first version.
- **MemoryMultipageTiff**: same as MemoryTiff, but the host keeps all pages and writes one multi-page TIFF at `AcquireCompleted`. `XferDone` finalizes only the current page; `TransferResult.PageCount` reports the number of pages.
- **MemFile**: chunks are concatenated and saved to a file in the session transfer directory; the result also exposes the bytes/image.
- **File**: client proposes a path inside its session directory; host validates the path (`FileTransferPolicy`), writes the file and reports it; client reads/deletes it.

## File system (cameras)

`Saraff.Twain 1.1.0` exposes `Twain32.FileSystem`, backed by `DG_CONTROL / DAT_FILESYSTEM`.
The host exposes it through `ITwainFileSystemHost`; most scanners return `IsSupported=false`,
so check support after opening the data source. Camera and file devices can change
directories and enumerate entries.

```csharp
await client.OpenDsmAsync();
await client.Host.SetDefaultSourceAsync(new SetSourceRequest { Index = 0 }, default);
await client.OpenDataSourceAsync();

if (await client.IsFileSystemSupportedAsync())
{
    await client.ChangeFileSystemDirectoryAsync("/");

    var cameras = await client.GetFileSystemCamerasAsync();
    foreach (var camera in cameras)
    {
        Console.WriteLine(camera.Path + " mask=0x" + camera.DeviceGroupMask.ToString("X"));
    }

    if (cameras.Length > 0)
    {
        await client.ChangeFileSystemDirectoryAsync(cameras[0].Path);
        var info = await client.GetFileSystemInfoAsync(cameras[0].Path);
        var entries = await client.GetFileSystemEntriesAsync();
    }
}
```

The browse context is state on the host. `GetFileSystemEntriesAsync` and
`GetFileSystemCamerasAsync` fully enumerate and close the context automatically. For manual
enumeration use `GetFirstFileAsync` / `GetNextFileAsync` and finish with
`CloseFileSystemContextAsync`; the host also performs a best-effort close before
`CloseDataSourceAsync`, `CloseDsmAsync` and `AcquireAsync`.

`GetFileSystemInfoAsync()` without a path requires an active browse context and can throw a
TWAIN sequence error otherwise. Pass a path to query an entry without enumerating.

## TIFF compression

Host-side compression is available for `MemoryTiff` and `MemoryMultipageTiff`. The host reports supported codecs in `HostInfo.TiffCompressions` (built-in `NONE`, `PACKBITS`, `LZW`, `ADOBE_DEFLATE`, `DEFLATE`, plus external plugins).

```csharp
await client.AcquireAsync(new AcquireRequest
{
    Mode = TransferMode.MemoryTiff,
    Transfer = new TransferOptions { TiffCompression = "LZW" }
});
```

- `null`/empty compression -> no compression (`NONE`).
- Unknown/unsupported codec -> `NotSupportedException`.
- The client can pre-validate against `client.Info.TiffCompressions`.
- `TransferResult.TiffCompression` reports the selected codec.

### External codec plugins

Copy plugin assemblies implementing `Saraff.Tiff.Core.ITiffCompressionCodec` into a `plugins` directory next to the host executable (or set `HostOptions.CodecPluginDirectory`). The host scans the directory, registers codec types in `Saraff.IoC` and resolves them with constructor injection; **no host rebuild is required**.

- `HostOptions.EnableCodecPlugins` (default `true`).
- `HostOptions.AllowCodecOverrides` (default `false`).
- `HostOptions.ContinueOnCodecPluginError` (default `false`).
- Do not copy `Saraff.Tiff.dll`/`Saraff.Twain.Aux.dll` into the plugins directory; the host assemblies are used.
- Custom codecs appear in `HostInfo.TiffCompressions` with `IsBuiltIn=false`.

## MemoryTiff limitations

TWAIN source MemXfer chunks must still be uncompressed (`TwCompression.None`) and chunky; the host does not decode compressed TWAIN chunks. Compression is applied by the host when writing TIFF. Supported bpp: 8/16/24/32/48/64. TIFF is written to a seekable `MemoryStream`/temp file and then copied to the pipe. MemoryMultipageTiff keeps all pages until AcquireCompleted and sends one final TIFF.


## Images, palette and extended info

Native transfer converts a packed DIB to BMP (`BmpImageHandler`) or TIFF (`TiffImageHandler`) before writing to the pipe. Memory transfer uses the palette from the `Palette` capability when available (8 bpp); otherwise it stores a grayscale palette. `XferDone` carries `ExtImageInfo` entries (values are base64 for byte arrays).

## Cancellation

`CancelAcquireAsync` sets an engine flag and is delivered through the next transfer event (`XferDone`, `MemXfer`, `SetupFileXfer`, ...). Saraff.Twain 1.1.0 does not expose a thread-agnostic cancel API, so an already-open modal DSM UI may need to be closed by the user.

## Threading

Saraff.Twain 1.1.0 enforces that every TWAIN operation runs on the thread that performed the first operation. The host routes all RPC methods through `StaDispatcher`; callbacks use `RunNestedUntil` so a client can call back into the host from an event handler. Do not call `Twain32` from the JSON-RPC thread.

## Build and test

```powershell
dotnet build .\Saraff.Twain.Aux.sln
dotnet test .\tests\Saraff.Twain.Aux.Tests\Saraff.Twain.Aux.Tests.csproj
dotnet pack .\src\Saraff.Twain.Aux\Saraff.Twain.Aux.csproj -c Release
```

The local test project targets `net10.0-windows` because the development machine only has the .NET 10 runtime; the library itself builds for `net48` and `net8.0-windows`.

## Publishing

See `docs/publishing.md` for the NuGet.org Trusted Publishing policy, the `NUGET_USER` secret and the tag-based release flow.

## Manual validation

See `docs/testing.md` for the scanner checklist and the elevated service/impersonation probe:

```powershell
.\scripts\test-scanner.ps1 -Mode native -Output C:\temp\scan.bmp
.\scripts\test-scanner.ps1 -Mode memtiff -Compression LZW -Output C:\temp\scan-lzw.tif
.\scripts\test-x86-twain-modes.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\test-service-impersonation.ps1
```

## License

LGPL-3.0-or-later. See `COPYING.txt` and `COPYING.LESSER.txt`.
