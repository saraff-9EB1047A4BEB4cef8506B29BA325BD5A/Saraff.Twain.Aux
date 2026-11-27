using System;
using System.Collections.Generic;
using System.Linq;
using Saraff.Tiff.Core;

namespace Saraff.Twain.Aux.Transfers;

public interface ITiffCompressionService
{
    IReadOnlyList<Contracts.TiffCompressionInfo> GetSupported();

    TiffCompression Resolve(string? nameOrId, out string canonicalName);

    byte[] Compress(TiffCompression compression, byte[] pixels, TiffCodecContext context);
}

public sealed class TiffCompressionService : ITiffCompressionService
{
    private static readonly HashSet<TiffCompression> BuiltIns = BuildBuiltIns();
    private readonly TiffCodecRegistry _registry;

    public TiffCompressionService()
        : this(new TiffCodecRegistry())
    {
    }

    public TiffCompressionService(TiffCodecRegistry registry)
    {
        this._registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    public TiffCodecRegistry Registry => this._registry;

    public IReadOnlyList<Contracts.TiffCompressionInfo> GetSupported()
    {
        var values = Enum.GetValues(typeof(TiffCompression))
            .Cast<TiffCompression>()
            .Where(this._registry.Contains)
            .Select(value => new Contracts.TiffCompressionInfo
            {
                Id = (int)value,
                Name = Enum.GetName(typeof(TiffCompression), value) ?? ((int)value).ToString(),
                IsBuiltIn = BuiltIns.Contains(value)
            })
            .OrderBy(info => info.Id)
            .ToArray();

        return values;
    }

    public TiffCompression Resolve(string? nameOrId, out string canonicalName)
    {
        if (string.IsNullOrWhiteSpace(nameOrId))
        {
            canonicalName = TiffCompression.NONE.ToString();
            return TiffCompression.NONE;
        }

        if (!Enum.TryParse<TiffCompression>(nameOrId, ignoreCase: true, out var compression) ||
            !this._registry.Contains(compression))
        {
            if (!int.TryParse(nameOrId, out var id) ||
                !this._registry.Contains((TiffCompression)id))
            {
                throw new NotSupportedException(
                    "TIFF compression is not supported: " + nameOrId + ". Supported: " +
                    string.Join(", ", this.GetSupported().Select(item => item.Name)) + ".");
            }

            compression = (TiffCompression)id;
        }

        canonicalName = Enum.GetName(typeof(TiffCompression), compression) ?? ((int)compression).ToString();
        return compression;
    }

    public byte[] Compress(TiffCompression compression, byte[] pixels, TiffCodecContext context)
    {
        if (compression == TiffCompression.NONE)
        {
            return pixels;
        }

        if (!this._registry.Contains(compression))
        {
            throw new NotSupportedException("TIFF compression is not supported: " + compression + ".");
        }

        return this._registry.Get(compression).Compress(pixels, context);
    }

    public void Register(ITiffCompressionCodec codec, bool allowOverride)
    {
        if (codec is null)
        {
            throw new ArgumentNullException(nameof(codec));
        }

        if (this._registry.Contains(codec.Compression))
        {
            if (!allowOverride)
            {
                throw new InvalidOperationException(
                    "A TIFF codec is already registered for " + codec.Compression + ".");
            }

            this._registry.RegisterOrReplace(codec);
            return;
        }

        this._registry.Register(codec);
    }

    private static HashSet<TiffCompression> BuildBuiltIns()
    {
        var registry = new TiffCodecRegistry();
        return Enum.GetValues(typeof(TiffCompression))
            .Cast<TiffCompression>()
            .Where(registry.Contains)
            .ToHashSet();
    }
}
