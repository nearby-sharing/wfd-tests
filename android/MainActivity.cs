using Android.Content;
using Android.Content.PM;
using Android.Net;
using Android.Net.Wifi.P2p;
using Android.Runtime;
using System.Runtime.Versioning;
using static Android.Net.Wifi.P2p.WifiP2pManager;

namespace wfd_android;

[Activity(Label = "@string/app_name", MainLauncher = true)]
public class MainActivity : Activity
{
    ViewBindings _viewBindings = null!;

    ISharedPreferences? _prefs;
    const string PeerAddressKey = "peerAddress";
    const string SsidKey = "ssid";
    const string PskKey = "psk";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        SetContentView(Resource.Layout.activity_main);
        _viewBindings = new(this);

        _prefs = GetPreferences(FileCreationMode.Private);
        _viewBindings.PeerAddressEditText.Text = _prefs?.GetString(PeerAddressKey, defValue: "");
        _viewBindings.SsidEditText.Text = _prefs?.GetString(SsidKey, defValue: "");
        _viewBindings.PskEditText.Text = _prefs?.GetString(PskKey, defValue: "");

        _viewBindings.StartGOButton.Click += StartGOButton_Click;
        _viewBindings.StartClientButton.Click += StartClientButton_Click;
        _viewBindings.CancelButton.Click += CancelButton_Click;
    }

    private void StartGOButton_Click(object? sender, EventArgs e)
        => Execute(isClient: false);

    private void StartClientButton_Click(object? sender, EventArgs e)
        => Execute(isClient: true);

    CancellationTokenSource? _cancellation;
    private void CancelButton_Click(object? sender, EventArgs e)
        => _cancellation?.Cancel();

    private void Execute(bool isClient) => this.RunAsync(async () =>
    {
        Interlocked.Exchange(ref _cancellation, new())?.Cancel();

        if (!OperatingSystem.IsAndroidVersionAtLeast(36))
            throw new InvalidOperationException("WFD is only supported on api >= 36");

        await RequestPermission([Android.Manifest.Permission.AccessWifiState, Android.Manifest.Permission.ChangeWifiState, Android.Manifest.Permission.NearbyWifiDevices]);

        var ssid = _viewBindings.SsidEditText.Text ?? "";
        var psk = _viewBindings.PskEditText.Text ?? "";
        var peerAddressStr = _viewBindings.PeerAddressEditText.Text;

        MacAddress? peerAddress = null;
        if (!string.IsNullOrWhiteSpace(peerAddressStr))
            peerAddress = MacAddress.FromString(peerAddressStr);

        _prefs?.Edit()!
            .PutString(SsidKey, ssid)!
            .PutString(PskKey, psk)!
            .PutString(PeerAddressKey, peerAddressStr)!
            .Commit();

        var manager = (WifiP2pManager?)GetSystemService(WifiP2pService) ?? throw new InvalidOperationException("Could not get service");
        var channel = manager.Initialize(this, MainLooper, listener: null) ?? throw new InvalidOperationException("Could not create WiFi-Direct channel");

        var groupInfo = await manager.RequestGroupInfoAsync(channel);
        if (groupInfo != null)
            await manager.RemoveGroupAsync(channel);

        if (isClient)
            await Client(manager, channel, peerAddress, ssid, psk, _cancellation.Token);
        else
            await GO(manager, channel, peerAddress, ssid, psk, _cancellation.Token);
    });


    #region GO
    [SupportedOSPlatform("android36.0")]
    async Task GO(WifiP2pManager manager, Channel channel, MacAddress? peerAddress, string ssid, string psk, CancellationToken cancellation)
    {
        PeersListener peerListener = new(this);
        manager.RegisterWifiP2pListener(MainExecutor!, peerListener);
        try
        {
            var config = new WifiP2pConfig.Builder()
                .SetNetworkName(ssid)
                .SetPassphrase(psk)
                .SetDeviceAddress(peerAddress)
                .SetAuthorizeConnectionFromPeerEnabled(enabled: peerAddress != null)
                .Build();
            System.Diagnostics.Debug.Print(config.ToString());

            var groupInfo = await manager.CreateGroupAsync(channel, config);
            try
            {
                _ = new AlertDialog.Builder(this)
                    .SetTitle("Group created")!
                    .SetMessage(groupInfo.ToString())!
                    .SetNeutralButton("Ok", (s, e) => { })!
                    .Show();

                await cancellation.AwaitCancellation();
            }
            finally
            {
                manager.RemoveGroup(channel, null);
            }
        }
        finally
        {
            manager.UnregisterWifiP2pListener(peerListener);
        }
    }

    sealed class PeersListener(Context ctx) : Java.Lang.Object, IWifiP2pListener
    {
        void IWifiP2pListener.OnPeerListChanged(WifiP2pDeviceList p2pDeviceList)
        {
            System.Text.StringBuilder peers = new();
            foreach (var client in p2pDeviceList.DeviceList ?? [])
            {
                peers.Append($"{client.DeviceName ?? "no name"} {client.DeviceAddress}");
                if (OperatingSystem.IsAndroidVersionAtLeast(35))
                    peers.Append($" {client.IpAddress?.ToString() ?? "no ip"}");
                peers.AppendLine();
            }
            _ = new AlertDialog.Builder(ctx)
                .SetTitle("Peer List changed")!
                .SetMessage(peers.ToString())!
                .SetNeutralButton("Ok", (s, e) => { })!
                .Show();
        }
    }
    #endregion


    #region Client
    [SupportedOSPlatform("android36.0")]
    async Task Client(WifiP2pManager manager, Channel channel, MacAddress? peerAddress, string ssid, string psk, CancellationToken cancellation)
    {
        var config = new WifiP2pConfig.Builder()
            .SetNetworkName(ssid)
            .SetPassphrase(psk)
            // .SetDeviceAddress(peerAddress) Do not set the DeviceAddress as android treats this as the BSSID
            .Build();
        System.Diagnostics.Debug.Print(config.ToString());

        try
        {
            var groupInfo = await manager.ConnectAsync(channel, config);

            _ = new AlertDialog.Builder(this)
               .SetTitle("Connected to GO")!
               .SetMessage(groupInfo.ToString())!
               .SetNeutralButton("Ok", (s, e) => { })!
               .Show();

            await cancellation.AwaitCancellation();
        }
        finally
        {
            manager.CancelConnect(channel, null);
            manager.RemoveGroup(channel, null);
        }
    }
    #endregion


    #region Permissions
    Task RequestPermission(string[] permissions)
    {
        short id;
        do
        {
            id = unchecked((short)Random.Shared.Next());
        } while (id < 0);

        TaskCompletionSource promise = new();
        _permissionPromises.Add(id, promise);

        RequestPermissions(permissions, requestCode: id);

        return promise.Task;
    }

    readonly Dictionary<short, TaskCompletionSource> _permissionPromises = [];
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
    {
        if (!_permissionPromises.TryGetValue(unchecked((short)requestCode), out var promise))
            return;

        var success = grantResults.All(x => x == Permission.Granted);
        if (success)
            _ = promise.TrySetResult();
        else
            _ = promise.TrySetCanceled();
    }
    #endregion

    sealed class ViewBindings(Activity view)
    {
        public EditText PeerAddressEditText { get; } = view.FindViewById<EditText>(Resource.Id.PeerAddressEditText) ?? throw new InvalidOperationException("View not found");
        public EditText SsidEditText { get; } = view.FindViewById<EditText>(Resource.Id.SsidEditText) ?? throw new InvalidOperationException("View not found");
        public EditText PskEditText { get; } = view.FindViewById<EditText>(Resource.Id.PskEditText) ?? throw new InvalidOperationException("View not found");

        public Button StartGOButton { get; } = view.FindViewById<Button>(Resource.Id.StartGOButton) ?? throw new InvalidOperationException("View not found");
        public Button StartClientButton { get; } = view.FindViewById<Button>(Resource.Id.StartClientButton) ?? throw new InvalidOperationException("View not found");
        public Button CancelButton { get; } = view.FindViewById<Button>(Resource.Id.CancelButton) ?? throw new InvalidOperationException("View not found");
    }
}
