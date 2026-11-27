using System;
using Saraff.Twain.Aux.Contracts;

namespace Saraff.Twain.Aux.Host;

public interface ITwainEngine
{
    string? DsmPath { get; set; }

    HostInfo GetHostInfo();

    void OpenDsm();

    void CloseDsm();

    SourceInfo[] GetSources();

    int GetDefaultSource();

    void SetDefaultSource(int index);

    bool SelectSource();

    bool OpenDataSource();

    bool CloseDataSource();

    CapabilityValue GetCapability(CapabilityRequest request);

    void SetCapability(SetCapabilityRequest request);

    void ResetCapability(string name);

    void ResetAllCapabilities();

    int IsCapabilitySupported(string name);

    void Acquire(AcquireRequest request);

    void CancelAcquire();

    ImageInfoDto GetImageInfo();

    ExtImageInfoDto[] GetExtImageInfo();

    string GetSourceProductName(int index);

    SourceIdentityDto GetSourceIdentity(int index);

    bool GetIsSourceTwain2Compatible(int index);

    byte[] GetImageBytes(int index);

    FileInfoDto GetImageFile(int index);

    ColorPaletteDto GetPalette();

    ColorPaletteDto GetDefaultPalette();

    void SetPalette(ColorPaletteDto palette);

    void ResetPalette(ColorPaletteDto palette);

    HostState GetState();
}
