using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace wfd_windows.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct WFDGroupInfo()
{
    public InlineMacAddress localAddress;
    private readonly ushort padding = 0;
    public int ssidLength;
    public SSID ssid;

    public readonly InlineMacAddress LocalAddress => localAddress;
    public string Ssid => Encoding.ASCII.GetString(ssid[..ssidLength]);
};

[InlineArray(length: 32)]
internal struct SSID
{
    byte _b0;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe readonly struct WFDGroupHandle
{
    private readonly WFDGroupInfo* info;

    public readonly ref WFDGroupInfo Info => ref *info;
}
