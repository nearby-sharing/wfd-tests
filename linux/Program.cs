using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using Tmds.DBus.Protocol;
using wfd_linux;
using wfd_linux.Interop;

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

    using DBusConnection connection = new(DBusAddress.System!);
    await connection.ConnectAsync();

    wpa_supplicant1 supplicant = new(connection, "fi.w1.wpa_supplicant1", "/fi/w1/wpa_supplicant1");
    var caps = await supplicant.GetCapabilitiesAsync();
    if (!caps.Contains("p2p"))
        throw new InvalidOperationException("p2p is not supported");

    var allInterfaces = await supplicant.GetInterfacesAsync();
    var defaultInterfacePath = allInterfaces.FirstOrDefault();
    if (defaultInterfacePath == null)
        throw new InvalidOperationException("No interfaces found in wpa_supplicant");

    Interface @interface = new(connection, "fi.w1.wpa_supplicant1", defaultInterfacePath);

    // WFD on windows requires a value for 
    // See wlansvc.dll!WFDGetDeviceInfo
    await @interface.SetDeviceNameAsync(Environment.MachineName);

    P2PDevice device = new(connection, "fi.w1.wpa_supplicant1", defaultInterfacePath);

    if (mode == ExecutionMode.GroupOwner)
        throw new NotImplementedException();
    else if (mode == ExecutionMode.Client)
        await Client(
            device,
            peerAddress,
            ssid ?? throw new InvalidOperationException("No ssid specified for client"),
            psk ?? throw new InvalidOperationException("No psk specified for client")
        );
    else
        throw new UnreachableException();
});

return await cmd.Parse(args).InvokeAsync();


#region Client
static async Task Client(P2PDevice device, PhysicalAddress peerAddress, string ssid, string psk)
{
    ObjectPath? groupPath = null;
    Task<IPAddress> connectTask;
    try
    {
        (groupPath, connectTask) = await Connect(device, peerAddress, ssid, psk);

        Console.WriteLine($"Connecting to go...");
        var goIp = await connectTask;
        Console.WriteLine($"Connected to GO with IP = {goIp}");

        await Console.WaitForCancel();
    }
    finally
    {
        if (groupPath != null)
            await device.RemovePersistentGroupAsync(groupPath.Value);
    }
}

static async Task<(ObjectPath groupPath, Task<IPAddress> connectTask)> Connect(P2PDevice device, PhysicalAddress peerAddress, string ssid, string psk)
{
    ArgumentOutOfRangeException.ThrowIfGreaterThan(psk.Length, 64);
    bool isNetworkKey = psk.Length == 64;

    TaskCompletionSource<IPAddress> promise = new();
    using var groupObserver = await device.WatchGroupStartedAsync((properties) =>
    {
        if (!properties.TryGetValue("IpAddrGo", out var ipGoVariant))
            return;

        _ = promise.TrySetResult(new IPAddress(ipGoVariant.GetArray<byte>()));
    });

    using var failureObserver = await device.WatchGroupFormationFailureAsync(async reason =>
    {
        _ = promise.TrySetException(new InvalidOperationException(reason));
    });

    var groupPath = await device.AddPersistentGroupAsync(new()
    {
        { "go_p2p_dev_addr", peerAddress.Format() },
        { "ssid", ssid },
        { "psk", isNetworkKey ? VariantValue.Array(Convert.FromHexString(psk)) : VariantValue.String(psk) },
        { "mode", 0 }, // GO = 3, Client = 0
    });

    await device.GroupAddAsync(new()
    {
        { "persistent", true },
        { "persistent_group_object", groupPath },
    });

    return (groupPath, promise.Task);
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
