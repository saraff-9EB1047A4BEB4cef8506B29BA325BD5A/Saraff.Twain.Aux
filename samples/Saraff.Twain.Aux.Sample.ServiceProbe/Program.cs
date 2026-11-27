using System;
using System.IO;
using System.Threading;
using Saraff.Twain.Aux.Client;

namespace Saraff.Twain.Aux.Sample.ServiceProbe;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var hostPath = args.Length > 0
            ? args[0]
            : Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..",
                "samples", "Saraff.Twain.Aux.Sample.Host", "bin", "Debug", "net48",
                "Saraff.Twain.Aux.Sample.Host.exe"));

        var resultPath = args.Length > 1
            ? args[1]
            : Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux", "service-probe.txt");

        var directory = Path.GetDirectoryName(Path.GetFullPath(resultPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        TwainAuxClient? client = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            client = TwainAuxClient.ConnectAsync(new TwainAuxClientOptions
            {
                HostPath = hostPath,
                ConnectTimeout = TimeSpan.FromSeconds(30),
                LaunchMode = HostLaunchMode.Auto
            }, timeout.Token).GetAwaiter().GetResult();

            var state = client.GetStateAsync(timeout.Token).GetAwaiter().GetResult();
            File.WriteAllText(resultPath,
                "OK protocol=" + client.Info.ProtocolVersion +
                " bitness=" + client.Info.Bitness +
                " userSid=" + (client.Info.UserSid ?? "<none>") +
                " dsmOpen=" + state.IsDsmOpen + Environment.NewLine);
            return 0;
        }
        catch (Exception exception)
        {
            File.WriteAllText(resultPath, "FAIL " + exception + Environment.NewLine);
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            if (client is not null)
            {
                client.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
    }
}
