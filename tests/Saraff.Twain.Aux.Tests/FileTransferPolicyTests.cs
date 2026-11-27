using System;
using System.IO;
using Saraff.Twain.Aux.Host;
using Xunit;

namespace Saraff.Twain.Aux.Tests;

public sealed class FileTransferPolicyTests
{
    [Fact]
    public void AcceptsPathInsideRootAndCleansUp()
    {
        var root = Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux.Tests", Guid.NewGuid().ToString("N"));
        var policy = new FileTransferPolicy(root, null);
        try
        {
            var requested = Path.Combine(policy.Root, "requested.bmp");
            var path = policy.GetFilePath(0, requested, "Bmp");
            Assert.Equal(Path.GetFullPath(requested), path);
            File.WriteAllText(path, "x");
            Assert.True(File.Exists(path));

            policy.Cleanup();
            Assert.False(File.Exists(path));
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch
            {
            }
        }
    }

    [Fact]
    public void RejectsPathOutsideRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux.Tests", Guid.NewGuid().ToString("N"));
        var policy = new FileTransferPolicy(root, null);
        try
        {
            var outside = Path.Combine(Path.GetTempPath(), "outside-" + Guid.NewGuid().ToString("N") + ".bmp");
            var path = policy.GetFilePath(3, outside, "Bmp");
            Assert.StartsWith(policy.Root, path, StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(outside, path);
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch
            {
            }
        }
    }
}
