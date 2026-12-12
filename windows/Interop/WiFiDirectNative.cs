using Microsoft.Win32.SafeHandles;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.WiFi;

namespace wfd_windows.Interop;

internal static partial class WiFiDirectNative
{
    [LibraryImport("wlanapi.dll", EntryPoint = "WFDOpenHandleInt")]
    public static partial uint WFDOpenHandleInt(uint dwClientVersion, out uint pdwNegotiatedVersion, out SafeFileHandle phClientHandle);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDCloseHandleInt")]
    public static partial uint WFDCloseHandleInt(SafeFileHandle hClientHandle);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDStartUsingGroupInt")]
    public static partial uint WFDStartUsingGroupInt(SafeFileHandle handle, nint a, out WFDGroupHandle cookie);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDQueryPropertyInt")]
    public static unsafe partial uint WFDQueryPropertyInt(SafeFileHandle handle, WFDProperty propertyId, out uint size, out void* data);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDSetPropertyInt")]
    public static unsafe partial uint WFDSetPropertyInt(SafeFileHandle handle, WFDProperty propertyId, uint size, void* data);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDFreeMemoryInt")]
    public static unsafe partial uint WFDFreeMemoryInt(void* data);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDStopUsingGroupInt")]
    public static partial uint WFDStopUsingGroupInt(SafeFileHandle handle, WFDGroupHandle cookie);

    [LibraryImport("wlanapi.dll", EntryPoint = "WFDRegisterNotificationInt")]
    public static partial uint WFDRegisterNotificationInt(SafeFileHandle handle, WFDNotificationSource sources, [MarshalAs(UnmanagedType.Bool)] bool ignoreDuplicates, NotificationCallback callback, nint context, nint reserved);

    [DllImport("wlanapi.dll", EntryPoint = "WFDStartOpenSessionInt")]
    public static extern unsafe uint WFDStartOpenSessionInt(SafeHandle hClientHandle, InlineMacAddress pDeviceAddress, void* pvContext, WFD_OPEN_SESSION_COMPLETE_CALLBACK pfnCallback, PCWSTR profileString, nint fireWallConfiguration, out SafeFileHandle phSessionHandle);

    [DllImport("wlanapi.dll", EntryPoint = "WFDGetSessionEndpointPairsInt")]
    public static extern unsafe uint WFDGetSessionEndpointPairsInt(HANDLE hSession, out WFD_SESSION_ENDPOINT_PAIR a, out WFD_SESSION_ENDPOINT_PAIR b);

    public static unsafe uint WFDStartOpenSessionInt(SafeHandle hClientHandle, PhysicalAddress pDeviceAddress, nint pvContext, WFD_OPEN_SESSION_COMPLETE_CALLBACK pfnCallback, string profileString, nint fireWallConfiguration, out SafeFileHandle phSessionHandle)
    {
        ushort* pProfileString = Utf16StringMarshaller.ConvertToUnmanaged(profileString);
        try
        {
            InlineMacAddress addressNative = new();
            pDeviceAddress.GetAddressBytes().CopyTo(addressNative);
            return WFDStartOpenSessionInt(hClientHandle, addressNative, (void*)pvContext, pfnCallback, (char*)pProfileString, fireWallConfiguration, out phSessionHandle);
        }
        finally
        {
            Utf16StringMarshaller.Free(pProfileString);
        }
    }
}

public delegate void NotificationCallback(ref WFDNotificationData data, nint context);
