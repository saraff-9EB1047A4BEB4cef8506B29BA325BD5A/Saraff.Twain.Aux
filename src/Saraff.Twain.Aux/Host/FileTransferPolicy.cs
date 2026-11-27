using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Host;

public sealed class FileTransferPolicy
{
    private readonly string _root;
    private readonly HashSet<string> _created = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public FileTransferPolicy(string? requestedRoot, string? fallbackRoot, string? clientSid = null)
    {
        var candidate = !string.IsNullOrWhiteSpace(requestedRoot) ? requestedRoot : fallbackRoot;
        this._root = string.IsNullOrWhiteSpace(candidate)
            ? Path.Combine(Path.GetTempPath(), "Saraff.Twain.Aux", Guid.NewGuid().ToString("N"))
            : Path.GetFullPath(candidate!);

        Directory.CreateDirectory(this._root);
        TryApplyAcl(this._root, clientSid);
    }

    public string Root => this._root;

    public string GetFilePath(int imageIndex, string? requestedPath, string? format)
    {
        string path;
        if (!string.IsNullOrWhiteSpace(requestedPath))
        {
            path = Path.GetFullPath(requestedPath!);
            if (!this.IsInsideRoot(path))
            {
                path = this.CreateGeneratedPath(imageIndex, format);
            }
        }
        else
        {
            path = this.CreateGeneratedPath(imageIndex, format);
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        this._created.Add(path);
        return path;
    }

    public void Cleanup()
    {
        foreach (var path in this._created)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        this._created.Clear();
    }

    private static void TryApplyAcl(string directory, string? clientSid)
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
            security.AddAccessRule(new FileSystemAccessRule(current, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));

            if (!string.IsNullOrWhiteSpace(clientSid) && !string.Equals(clientSid, current.Value, StringComparison.OrdinalIgnoreCase))
            {
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(clientSid), FileSystemRights.Modify, inherit, PropagationFlags.None, AccessControlType.Allow));
            }

            new DirectoryInfo(directory).SetAccessControl(security);
        }
        catch
        {
        }
    }

    private string CreateGeneratedPath(int imageIndex, string? format)
    {
        var extension = GetExtension(format);
        return Path.Combine(
            this._root,
            "scan-" + imageIndex + "-" + Guid.NewGuid().ToString("N") + extension);
    }

    private bool IsInsideRoot(string path)
    {
        try
        {
            var root = this._root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var parent = Path.GetDirectoryName(path);
            while (!string.IsNullOrEmpty(parent))
            {
                var attributes = File.GetAttributes(parent);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }

                if (string.Equals(Path.GetFullPath(parent), this._root, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                parent = Path.GetDirectoryName(parent);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetExtension(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return ".img";
        }

        return format!.ToUpperInvariant() switch
        {
            "BMP" => ".bmp",
            "TIFF" or "TIF" => ".tif",
            "JPEG" or "JPG" => ".jpg",
            "PNG" => ".png",
            _ => ".img"
        };
    }
}
