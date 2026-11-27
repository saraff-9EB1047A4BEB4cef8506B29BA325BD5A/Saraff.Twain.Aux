using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Saraff.IoC;
using Saraff.Tiff.Core;
using Saraff.Twain.Aux.Transfers;

namespace Saraff.Twain.Aux.Host;

/// <summary>
/// Loads external TIFF compression codecs from plugin assemblies and registers
/// them in the host's Saraff.IoC container.
/// </summary>
public static class CodecPluginLoader
{
    private static readonly object ResolverSync = new object();
    private static readonly HashSet<string> ResolverDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static bool _resolverInstalled;

    public static IReadOnlyList<ITiffCompressionCodec> Load(
        ServiceContainer container,
        TiffCompressionService service,
        HostOptions options)
    {
        if (container is null)
        {
            throw new ArgumentNullException(nameof(container));
        }

        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (!options.EnableCodecPlugins)
        {
            return Array.Empty<ITiffCompressionCodec>();
        }

        var directory = string.IsNullOrWhiteSpace(options.CodecPluginDirectory)
            ? Path.Combine(AppContext.BaseDirectory, "plugins")
            : Path.GetFullPath(options.CodecPluginDirectory!);

        if (!Directory.Exists(directory))
        {
            return Array.Empty<ITiffCompressionCodec>();
        }

        RegisterResolver(directory);

        var codecs = new List<ITiffCompressionCodec>();
        foreach (var file in Directory.GetFiles(directory, "*.dll").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (IsHostAssembly(file))
            {
                continue;
            }

            try
            {
                var assembly = Assembly.LoadFrom(file);
                foreach (var type in GetLoadableTypes(assembly))
                {
                    if (!type.IsClass || type.IsAbstract || !type.IsPublic ||
                        !typeof(ITiffCompressionCodec).IsAssignableFrom(type))
                    {
                        continue;
                    }

                    var name = type.AssemblyQualifiedName ?? type.FullName ?? type.Name;
                    container.Register(
                        typeof(ITiffCompressionCodec),
                        type,
                        ServiceLifetime.Transient,
                        name);

                    var codec = (ITiffCompressionCodec)container.ResolveNamed<ITiffCompressionCodec>(name);
                    service.Register(codec, options.AllowCodecOverrides);
                    codecs.Add(codec);
                    Trace.TraceInformation("Saraff.Twain.Aux: loaded TIFF codec " + type.FullName + " from " + file);
                }
            }
            catch (Exception exception)
            {
                if (!options.ContinueOnCodecPluginError)
                {
                    throw new InvalidOperationException(
                        "Failed to load TIFF codec plugin '" + file + "': " + exception.Message,
                        exception);
                }

                Trace.TraceWarning("Saraff.Twain.Aux: skipped TIFF codec plugin '" + file + "': " + exception);
            }
        }

        return codecs;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type is not null)!;
        }
    }

    private static bool IsHostAssembly(string path)
    {
        var name = Path.GetFileName(path);
        return name.Equals("Saraff.Tiff.dll", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Saraff.Twain.dll", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Saraff.Twain.Aux.dll", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Saraff.Twain.Aux.Contracts.dll", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("Saraff.IoC", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
               name.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase);
    }

    private static void RegisterResolver(string directory)
    {
        lock (ResolverSync)
        {
            ResolverDirectories.Add(directory);
            if (_resolverInstalled)
            {
                return;
            }

            AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
            {
                var simpleName = new AssemblyName(args.Name).Name;
                if (string.IsNullOrWhiteSpace(simpleName))
                {
                    return null;
                }

                var fileName = simpleName + ".dll";
                foreach (var candidateDirectory in ResolverDirectories)
                {
                    var path = Path.Combine(candidateDirectory, fileName);
                    if (File.Exists(path))
                    {
                        return Assembly.LoadFrom(path);
                    }
                }

                return null;
            };
            _resolverInstalled = true;
        }
    }
}
