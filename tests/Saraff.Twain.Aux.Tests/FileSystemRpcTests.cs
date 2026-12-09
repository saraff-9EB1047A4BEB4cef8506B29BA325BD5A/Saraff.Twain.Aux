using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Saraff.Twain;
using Saraff.Twain.Aux.Client;
using Saraff.Twain.Aux.Contracts;
using Saraff.Twain.Aux.Host;
using Saraff.Twain.Aux.Threading;
using Saraff.Twain.Aux.Transport;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class FileSystemRpcTests
{
    [Fact]
    public async Task FileSystemCallsRoundTripAndRunOnStaThread()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        FakeTwainEngine? engine = null;
        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => engine = new FakeTwainEngine(callbacks, dispatcher),
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });

        try
        {
            Assert.True((client.Info.Features & AuxFeatures.FileSystem) != 0);
            Assert.True(await client.IsFileSystemSupportedAsync());

            Assert.Equal("/camera", await client.ChangeFileSystemDirectoryAsync("/camera"));
            Assert.Equal("/camera", engine!.FileSystemDirectory);

            var info = await client.GetFileSystemInfoAsync("/camera");
            Assert.NotNull(info);
            Assert.True(info!.IsCamera);
            Assert.Equal(FileSystemEntryType.Camera, info.FileType);

            var first = await client.GetFirstFileAsync();
            Assert.NotNull(first);
            Assert.Equal("/camera", first!.Path);

            var second = await client.GetNextFileAsync();
            Assert.NotNull(second);
            Assert.Equal("/image", second!.Path);
            Assert.Null(await client.GetNextFileAsync());
            Assert.True(engine.FileSystemContextActive);

            await client.CloseFileSystemContextAsync();
            Assert.False(engine.FileSystemContextActive);
            Assert.Equal(1, engine.FileSystemCloseCount);

            var entries = await client.GetFileSystemEntriesAsync();
            Assert.Equal(2, entries.Length);

            var cameras = await client.GetFileSystemCamerasAsync();
            Assert.Single(cameras);
            Assert.True(engine.AllCallsWereOnDispatcherThread);
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public async Task FileSystemConvenienceApiIsGatedByHostFeature()
    {
        var pair = InMemoryTransport.CreatePair();
        var dispatcher = new StaDispatcher();
        dispatcher.Start();

        var hostTask = AuxHostEndpoint.RunAsync(
            pair.Server,
            callbacks => new FakeTwainEngine(callbacks, dispatcher) { SupportsFileSystem = false },
            dispatcher,
            new HostOptions(),
            CancellationToken.None);

        var client = await TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
        {
            TransportFactory = () => pair.Client,
            ConnectTimeout = TimeSpan.FromSeconds(10)
        });

        try
        {
            Assert.True((client.Info.Features & AuxFeatures.FileSystem) == 0);
            await Assert.ThrowsAsync<NotSupportedException>(() => client.IsFileSystemSupportedAsync());
            await Assert.ThrowsAsync<NotSupportedException>(() => client.GetFileSystemCamerasAsync());
        }
        finally
        {
            await client.DisposeAsync();
        }

        await WaitForHostAsync(hostTask);
        await dispatcher.DisposeAsync();
    }

    [Fact]
    public void AuxFeaturesConverterWritesNumbersAndReadsLegacyStrings()
    {
        Assert.Equal("512", JsonSerializer.Serialize(AuxFeatures.FileSystem, JsonDefaults.Options));
        Assert.Equal("512", JsonSerializer.Serialize(AuxFeatures.FileSystem));

        var legacy = JsonSerializer.Deserialize<AuxFeatures>(
            "\"NativeTransfer, MemoryTransfer\"",
            JsonDefaults.Options);
        Assert.True((legacy & AuxFeatures.NativeTransfer) != 0);
        Assert.True((legacy & AuxFeatures.MemoryTransfer) != 0);

        var unknown = JsonSerializer.Deserialize<AuxFeatures>(
            "\"NativeTransfer, FutureFeature\"",
            JsonDefaults.Options);
        Assert.Equal(AuxFeatures.NativeTransfer, unknown);

        var numeric = JsonSerializer.Deserialize<AuxFeatures>("544", JsonDefaults.Options);
        Assert.True((numeric & AuxFeatures.FileSystem) != 0);

        var info = JsonSerializer.Deserialize<HostInfo>(
            "{\"protocolVersion\":\"2.3\",\"twainPackageVersion\":\"1.0.34\",\"features\":\"NativeTransfer, MemoryTransfer\"}",
            JsonDefaults.Options);
        Assert.NotNull(info);
        Assert.True((info!.Features & AuxFeatures.NativeTransfer) != 0);

        var legacyOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        legacyOptions.Converters.Add(new JsonStringEnumConverter());
        var oldClientReadsNewFlags = JsonSerializer.Deserialize<LegacyAuxFeatures>("513", legacyOptions);
        Assert.True((oldClientReadsNewFlags & LegacyAuxFeatures.NativeTransfer) != 0);
    }

    [Fact]
    public void FileSystemEntryTypeMappingCoversEveryTwainFileType()
    {
        var method = typeof(Twain32Engine).GetMethod(
            "MapFileSystemEntryType",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);

        foreach (TwainFileType value in Enum.GetValues(typeof(TwainFileType)))
        {
            var mapped = (FileSystemEntryType)method!.Invoke(null, new object[] { value })!;
            Assert.Equal(value.ToString(), mapped.ToString());
        }
    }

    [Flags]
    private enum LegacyAuxFeatures
    {
        None = 0,
        NativeTransfer = 1,
        MemoryTransfer = 2
    }

    private static async Task WaitForHostAsync(Task hostTask)
    {
        var completed = await Task.WhenAny(hostTask, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(hostTask, completed);
        await hostTask;
    }
}
