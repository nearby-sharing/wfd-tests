using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace wfd_windows.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct WFDDeviceProfileProperty()
{
    readonly int count = 1;
    public WFDDeviceProfileHeader header;
};

[StructLayout(LayoutKind.Sequential)]
internal struct WFDDeviceProfileHeader()
{
    public InlineMacAddress peerAddress;
    private readonly ushort padding = 0;
    public WFDGroupInfo groupInfo;
    public int offset;
    public int length;
}

[DebuggerDisplay("{ToString()}")]
[InlineArray(length: 6)]
internal struct InlineMacAddress
{
    byte _b0;

    public readonly override string ToString()
        => $"{this[0]:X2}:{this[1]:X2}:{this[2]:X2}:{this[3]:X2}:{this[4]:X2}:{this[5]:X2}";
}

[InlineArray(length: 4)]
internal struct InlineIpv4Address
{
    byte _b0;

    public IPAddress ToIPAddress()
        => new(this);
}
