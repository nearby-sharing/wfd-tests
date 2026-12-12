using System.Runtime.InteropServices;
using Windows.Win32.Networking.WinSock;

namespace wfd_windows.Interop;

[StructLayout(LayoutKind.Sequential, Size = 0x100)]
internal struct WFD_SESSION_ENDPOINT_PAIR
{
    public SOCKADDR_INET RemoteAddress;
}
