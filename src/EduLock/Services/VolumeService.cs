using System;
using NAudio.CoreAudioApi;

namespace EduLock.Services;

/// <summary>通过 Windows Core Audio 控制主输出音量与静音。</summary>
public class VolumeService
{
    private readonly MMDeviceEnumerator _enumerator = new();

    private MMDevice? DefaultDevice()
    {
        try
        {
            return _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }
        catch
        {
            return null;
        }
    }

    public float GetVolume()
    {
        using var device = DefaultDevice();
        return device?.AudioEndpointVolume.MasterVolumeLevelScalar ?? 0f;
    }

    public void SetVolume(float scalar)
    {
        using var device = DefaultDevice();
        if (device is null) return;
        device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(scalar, 0f, 1f);
    }

    public bool GetMute()
    {
        using var device = DefaultDevice();
        return device?.AudioEndpointVolume.Mute ?? false;
    }

    public void SetMute(bool mute)
    {
        using var device = DefaultDevice();
        if (device is null) return;
        device.AudioEndpointVolume.Mute = mute;
    }

    public void ToggleMute() => SetMute(!GetMute());
}
