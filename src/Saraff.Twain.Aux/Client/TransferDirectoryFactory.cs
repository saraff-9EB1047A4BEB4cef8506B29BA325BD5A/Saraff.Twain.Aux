using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Saraff.Twain.Aux.Client;

internal static class TransferDirectoryFactory
{
    public static string Create(string? preferred, string? hostSid)
    {
        var directory = string.IsNullOrWhiteSpace(preferred)
            ? Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux", Guid.NewGuid().ToString("N"))
            : Path.GetFullPath(preferred!);

        Directory.CreateDirectory(directory);
        TryApplyAcl(directory, hostSid);
        return directory;
    }

    private static void TryApplyAcl(string directory, string? hostSid)
    {
        try
        {
            var current = WindowsIdentity.GetCurrent().User;
            if (current is null)
            {
                return;
            }

            var security = new DirectorySecurity();
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(
                current,
                FileSystemRights.FullControl,
                inherit,
                PropagationFlags.None,
                AccessControlType.Allow));

            if (!string.IsNullOrWhiteSpace(hostSid) && !string.Equals(hostSid, current.Value, StringComparison.OrdinalIgnoreCase))
            {
                security.AddAccessRule(new FileSystemAccessRule(
                    new SecurityIdentifier(hostSid),
                    FileSystemRights.Modify,
                    inherit,
                    PropagationFlags.None,
                    AccessControlType.Allow));
            }

            new DirectoryInfo(directory).SetAccessControl(security);
        }
        catch
        {
            // Best effort: a same-user host already has access through inherited ACLs.
        }
    }
}
