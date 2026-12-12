using Microsoft.Win32.SafeHandles;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using wfd_windows;
using wfd_windows.Interop;
using Windows.Win32.Networking.WinSock;
using static wfd_windows.Interop.WiFiDirectNative;
using static Windows.Win32.PInvoke;

RootCommand cmd =
[
    new Argument<ExecutionMode>("mode").Ref(out var modeArgument),
    new Argument<PhysicalAddress>("peerAddress")
    {
        CustomParser = MacAddressParser
    }.Ref(out var peerAddressArg),
    new Option<string>("--ssid").Ref(out var ssidOption),
    new Option<string>("--psk").Ref(out var pskOption)
];

cmd.SetAction(async ctx =>
{
    var mode = ctx.GetRequiredValue(modeArgument);
    var peerAddress = ctx.GetRequiredValue(peerAddressArg);
    var psk = ctx.GetValue(pskOption);
    var ssid = ctx.GetValue(ssidOption);

    WFDOpenHandleInt(WFD_API_VERSION, out _, out SafeFileHandle hWfd).AsWin32Error().ThrowOnError();
    try
    {
        WFDRegisterNotificationInt(
            hWfd,
            sources: WFDNotificationSource.WiFiDirectManager,
            ignoreDuplicates: false,
            NotificationCallback,
            context: 0,
            reserved: 0
        ).AsWin32Error().ThrowOnError();

        if (mode == ExecutionMode.GroupOwner)
            await GO(
                hWfd,
                peerAddress,
                psk ?? Convert.ToHexString(new byte[32]) // RandomNumberGenerator.GetBytes(count: 32)
            );
        else if (mode == ExecutionMode.Client)
            await Client(
                hWfd,
                peerAddress,
                ssid ?? throw new InvalidOperationException("No ssid specified for client"),
                psk ?? throw new InvalidOperationException("No psk specified for client")
            );
        else
            throw new UnreachableException();
    }
    finally
    {
        WFDCloseHandleInt(hWfd).AsWin32Error().ThrowOnError();
    }
});

return await cmd.Parse(args).InvokeAsync();


#region GO
static async Task GO(SafeFileHandle hWfd, PhysicalAddress peerAddress, string psk)
{
    WFDStartUsingGroupInt(hWfd, 0, out var hGroup).AsWin32Error().ThrowOnError();
    try
    {
        var groupInfo = hGroup.Info;
        Console.WriteLine($"GroupAddress = {groupInfo.LocalAddress}");

        // cdp.dll!cdp::WifiDirectApiWrapper::StartGOOnce overwrites localAddress with the result of QueryDeviceState
        QueryCapabilities(hWfd, out groupInfo.localAddress);
        Console.WriteLine($"LocalAddress = {groupInfo.LocalAddress}");

        AddDeviceProfile(
            hWfd,
            groupInfo,
            peerAddress,
            psk
        );

        await Console.WaitForCancel();
    }
    finally
    {
        WFDStopUsingGroupInt(hWfd, hGroup).AsWin32Error().ThrowOnError();
    }
}

static unsafe void AddDeviceProfile(SafeFileHandle hWfd, in WFDGroupInfo groupInfo, PhysicalAddress peerAddress, string psk)
{
    ArgumentOutOfRangeException.ThrowIfGreaterThan(psk.Length, 64);

    psk = DerivePsk(groupInfo.Ssid, psk);
    bool isNetworkKey = psk.Length == 64;

    string profile = $$"""
        <?xml version="1.0"?>
        <WFDProfile xmlns="http://www.microsoft.com/networking/WiFiDirect/profile/v1">
            <groupName>{{groupInfo.Ssid}}</groupName>
            <groupID>
                <deviceAddress>{{groupInfo.LocalAddress}}</deviceAddress>
                <SSID>{{groupInfo.Ssid}}</SSID>
            </groupID>
            <persistent>true</persistent>
            <localSettings>
                <role>GroupOwner</role>
                <deviceAddress>{{groupInfo.LocalAddress}}</deviceAddress>
            </localSettings>
            <security>
                <groupKey>
                    <keyType>{{(isNetworkKey ? "networkKey" : "passPhrase")}}</keyType>
                    <protected>false</protected>
                    <keyMaterial>{{psk}}</keyMaterial>
                </groupKey>
            </security>
        </WFDProfile>
        """;

    Console.WriteLine(profile);

    profile = profile.MinifyXml();

    Span<byte> buffer = new byte[sizeof(WFDDeviceProfileProperty) + 2 * profile.Length + 2];
    Debug.Assert(sizeof(WFDDeviceProfileProperty) == 64);

    ref var prop = ref MemoryMarshal.Cast<byte, WFDDeviceProfileProperty>(buffer)[0];
    prop = new()
    {
        header = new()
        {
            groupInfo = groupInfo,
            offset = sizeof(WFDDeviceProfileProperty),
            length = 2 * profile.Length,
        }
    };
    peerAddress.GetAddressBytes().AsSpan().CopyTo(prop.header.peerAddress);

    Encoding.Unicode.GetBytes(profile, buffer[sizeof(WFDDeviceProfileProperty)..]);

    fixed (byte* pBuffer = buffer)
    {
        WFDSetPropertyInt(hWfd, WFDProperty.PROPERTY_ADD_DEVICE_PROFILE, (uint)buffer.Length, pBuffer).AsWin32Error().ThrowOnError();
    }
}
#endregion


#region Client
static async Task Client(SafeFileHandle hWfd, PhysicalAddress peerAddress, string ssid, string psk)
{
    psk = DerivePsk(ssid, psk);

    var (hSession, connectionPromise) = StartSession(hWfd, peerAddress, ssid, psk);

    Console.WriteLine($"Connecting to GO {peerAddress.Format()} with ssid={ssid}");
    await connectionPromise;
    Console.WriteLine("Connection established");

    await Console.WaitForCancel();

    // TODO: Close session
}

static unsafe (SafeFileHandle hSession, Task connectionPromise) StartSession(SafeFileHandle hWfd, PhysicalAddress peerAddress, string ssid, string psk)
{
    ArgumentOutOfRangeException.ThrowIfGreaterThan(psk.Length, 64);
    bool isNetworkKey = psk.Length == 64;

    QueryCapabilities(hWfd, out var localAddress);

    string profile = $$"""
        <?xml version="1.0"?>
        <WFDProfile xmlns="http://www.microsoft.com/networking/WiFiDirect/profile/v1">
            <groupName>{{ssid}}</groupName>
            <groupID>
                <deviceAddress>{{peerAddress.Format()}}</deviceAddress>
                <SSID>{{ssid}}</SSID>
            </groupID>
            <persistent>true</persistent>
            <localSettings>
                <role>Client</role>
                <deviceAddress>{{localAddress}}</deviceAddress>
            </localSettings>
            <security>
                <groupKey>
                    <keyType>{{(isNetworkKey ? "networkKey" : "passPhrase")}}</keyType>
                    <protected>false</protected>
                    <keyMaterial>{{psk}}</keyMaterial>
                </groupKey>
            </security>
        </WFDProfile>
        """;

    Console.WriteLine(profile);

    TaskCompletionSource promise = new(TaskCreationOptions.RunContinuationsAsynchronously);
    WFDStartOpenSessionInt(
        hWfd,
        peerAddress,
        pvContext: 0,
        (hSession, pvContext, sessionInterface, dwError, dwReasonCode) =>
        {
            if (dwError == 0)
                _ = promise.TrySetResult();
            else
                _ = promise.TrySetException(new Exception($"error={dwError} reason={dwReasonCode}"));

            if (dwError != 0)
                return;

            var result = WFDGetSessionEndpointPairsInt(hSession, out var endpointPair, out _);
            if (result != 0)
                return;

            var remoteAddress = Unsafe.As<IN_ADDR, InlineIpv4Address>(ref endpointPair.RemoteAddress.Ipv4.sin_addr).ToIPAddress();
            Console.WriteLine($"Remote Address: {remoteAddress}");
        },
        profile,
        fireWallConfiguration: 0,
        out var hSession
    ).AsWin32Error().ThrowOnError();

    return (hSession, promise.Task);
}
#endregion


static unsafe void NotificationCallback(ref WFDNotificationData data, nint context)
{
    switch (data.NotificationCode)
    {
        case WFDNotificationCode.PeerStateChanged:
            var peerData = *(WFD_PEER_CHANGED_NOTIFICATION_DATA*)data.pData;
            Console.WriteLine($"Peer {peerData.state}: {peerData.someId} auth={peerData.authAlgorithm}");
            break;
        default:
            Console.WriteLine($"Notification: {data.NotificationCode}, Source: {data.NotificationSource}");
            break;
    }
}


#region Helpers
static unsafe void QueryCapabilities(SafeFileHandle hWfd, out InlineMacAddress localAddress)
{
    WFDQueryPropertyInt(hWfd, (WFDProperty)1, out var size, out var pData).AsWin32Error().ThrowOnError();
    try
    {
        Debug.Assert(size >= 0x70);

        localAddress = *(InlineMacAddress*)((byte*)pData + 4);
    }
    finally
    {
        _ = WFDFreeMemoryInt(pData);
    }
}

static unsafe void QueryDeviceState(SafeFileHandle hWfd)
{
    WFDQueryPropertyInt(hWfd, (WFDProperty)3, out var size, out var pData).AsWin32Error().ThrowOnError();
    try
    {
        Debug.Assert(size >= 0x4A4);
    }
    finally
    {
        _ = WFDFreeMemoryInt(pData);
    }
}

static string DerivePsk(string ssid, string passphrase)
{
    if (passphrase.Length == 64)
        return passphrase;

    var ssidBytes = Encoding.ASCII.GetBytes(ssid);
    return Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(passphrase, salt: ssidBytes, iterations: 4096, HashAlgorithmName.SHA1, outputLength: 32));
}
#endregion


static PhysicalAddress? MacAddressParser(ArgumentResult ctx)
{
    if (ctx.Tokens is not [{ Value: var token }])
    {
        ctx.AddError("Only a single token is supported");
        return null;
    }

    if (!PhysicalAddress.TryParse(token, out var result))
        ctx.AddError($"Invalid mac address '{token}'");

    return result;
}

enum ExecutionMode
{
    Client,
    GroupOwner
}
