using System.Threading;
using Saraff.Twain.Aux.Host;

namespace Saraff.Twain.Aux.Sample.Host;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var options = new HostOptions
        {
            TwainPackageVersion = "1.0.34"
        };

        TwainAuxHost.RunAsync(options, configure: null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}
