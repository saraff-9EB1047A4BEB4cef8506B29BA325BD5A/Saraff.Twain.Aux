using System;
using Saraff.Twain;

namespace Saraff.Twain.Aux.X86TwainModeProbe;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var failures = 0;
        failures += RunMode(twain2: false) ? 0 : 1;
        failures += RunMode(twain2: true) ? 0 : 1;
        Console.WriteLine(failures == 0 ? "X86 TWAIN MODES: PASS" : "X86 TWAIN MODES: FAIL");
        return failures == 0 ? 0 : 1;
    }

    private static bool RunMode(bool twain2)
    {
        Console.WriteLine("===== x86 IsTwain2Enable=" + twain2 + " =====");
        Twain32? twain = null;
        var sourceOpen = false;
        try
        {
            twain = new Twain32
            {
                IsTwain2Enable = twain2,
                ShowUI = false,
                DisableAfterAcquire = true
            };

            if (!twain.OpenDSM())
            {
                Console.WriteLine("  OpenDSM returned false.");
                return false;
            }

            Console.WriteLine("  IsTwain2Supported=" + twain.IsTwain2Supported + " Sources=" + twain.SourcesCount);
            if (twain.SourcesCount == 0)
            {
                Console.WriteLine("  SKIP: no TWAIN sources installed.");
                return true;
            }

            if (twain2 && !twain.IsTwain2Supported)
            {
                Console.WriteLine("  FAIL: TWAIN 2.x requested but DSM reports no support.");
                return false;
            }

            if (!twain2)
            {
                try
                {
                    twain.SetDefaultSource(0);
                    Console.WriteLine("  SetDefaultSource: OK (TWAIN 1.x accepted it).");
                }
                catch (TwainException exception)
                {
                    Console.WriteLine("  SetDefaultSource: expected TWAIN 1.x limitation: " + exception.Message);
                }
            }
            else
            {
                twain.SetDefaultSource(0);
                Console.WriteLine("  SetDefaultSource: OK");
            }

            if (!twain.OpenDataSource())
            {
                Console.WriteLine("  FAIL: OpenDataSource returned false.");
                return false;
            }

            sourceOpen = true;
            twain.AcquireError += (_, args) => Console.WriteLine("  AcquireError: " + args.Exception.Message);

            twain.Acquire();
            Console.WriteLine("  Acquire returned; ImageCount=" + twain.ImageCount);
            return true;
        }
        catch (Exception exception)
        {
            Console.WriteLine("  FAIL: " + exception.GetType().Name + ": " + exception.Message);
            return false;
        }
        finally
        {
            try
            {
                if (twain is not null)
                {
                    if (sourceOpen)
                    {
                        twain.CloseDataSource();
                    }

                    twain.CloseDSM();
                }
            }
            catch (Exception exception)
            {
                Console.WriteLine("  Cleanup: " + exception.Message);
            }
        }
    }
}
