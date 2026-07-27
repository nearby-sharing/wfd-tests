using Android.Net.Wifi.P2p;
using Android.Net.Wifi.P2p.Nsd;
using Android.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using static Android.Net.Wifi.P2p.WifiP2pManager;

namespace wfd_android;

internal static class Extensions
{
    public static async void RunAsync(this Activity activity, Func<Task> task)
    {
        try
        {
            await task();
        }
        catch (Exception ex)
        {
            // TODO: Check lifecycle

            _ = new AlertDialog.Builder(activity)
                .SetTitle(ex.GetType().Name)!
                .SetMessage(ex.Message)!
                .SetNeutralButton("Ok", (s, e) => { })!
                .Show();
        }
    }

    public static WifiP2pConfig.Builder SetJoinExistingGroup(this WifiP2pConfig.Builder builder, bool join)
    {
        IntPtr builderClass = JNIEnv.FindClass("android/net/wifi/p2p/WifiP2pConfig$Builder");

        IntPtr methodId = JNIEnv.GetMethodID(
            builderClass,
            "setJoinExistingGroup",
            "(Z)Landroid/net/wifi/p2p/WifiP2pConfig$Builder;"
        );

        if (methodId == IntPtr.Zero)
            throw new MethodAccessException("Did not find method 'setJoinExistingGroup'");

        JNIEnv.CallObjectMethod(
            builder.Handle,
            methodId,
            new JValue(join)
        );
        return builder;
    }

    public static Task AwaitCancellation(this CancellationToken token)
    {
        TaskCompletionSource promise = new();
        token.Register(() => _ = promise.TrySetResult());
        return promise.Task;
    }

    public static async Task<WifiP2pGroup?> RequestGroupInfoAsync(this WifiP2pManager manager, Channel channel)
    {
        GroupInfoPromise promise = new();
        manager.RequestGroupInfo(channel, promise);
        return await promise;
    }

    [SupportedOSPlatform("android35.0")]
    public static async Task<WifiP2pGroup> CreateGroupAsync(this WifiP2pManager manager, Channel channel, WifiP2pConfig config)
    {
        GroupCreationPromise promise = new();
        manager.RegisterWifiP2pListener(Application.Context.MainExecutor!, promise);
        try
        {
            ActionListener listener = new();
            manager.CreateGroup(channel, config, listener);
            await listener;

            return await promise;
        }
        finally
        {
            manager.UnregisterWifiP2pListener(promise);
        }
    }

    [SupportedOSPlatform("android35.0")]
    public static async Task<WifiP2pGroup> ConnectAsync(this WifiP2pManager manager, Channel channel, WifiP2pConfig config)
    {
        GroupCreationPromise promise = new();
        manager.RegisterWifiP2pListener(Application.Context.MainExecutor!, promise);
        try
        {
            ActionListener listener = new();
            manager.Connect(channel, config, listener);
            await listener;

            return await promise;
        }
        finally
        {
            manager.UnregisterWifiP2pListener(promise);
        }
    }

    public static async Task RemoveGroupAsync(this WifiP2pManager manager, Channel channel)
    {
        ActionListener listener = new();
        manager.RemoveGroup(channel, listener);
        await listener;
    }

    public static async Task AddLocalServiceAsync(this WifiP2pManager manager, Channel channel, WifiP2pServiceInfo service)
    {
        ActionListener listener = new();
        manager.AddLocalService(channel, service, listener);
        await listener;
    }

    sealed class ActionListener : Java.Lang.Object, IActionListener
    {
        readonly TaskCompletionSource _promise = new();
        public void OnFailure([GeneratedEnum] WifiP2pFailureReason reason)
            => _promise.SetException(new Exception(reason.ToString()));

        public void OnSuccess()
            => _promise.SetResult();

        public TaskAwaiter GetAwaiter()
            => _promise.Task.GetAwaiter();
    }

    sealed class GroupInfoPromise : Java.Lang.Object, IGroupInfoListener
    {
        readonly TaskCompletionSource<WifiP2pGroup?> _promise = new();

        public void OnGroupInfoAvailable(WifiP2pGroup? group)
            => _promise.TrySetResult(group);

        public TaskAwaiter<WifiP2pGroup?> GetAwaiter()
            => _promise.Task.GetAwaiter();
    }

    sealed class GroupCreationPromise : Java.Lang.Object, IWifiP2pListener
    {
        readonly TaskCompletionSource<WifiP2pGroup> _promise = new();

        void IWifiP2pListener.OnGroupCreated(WifiP2pInfo p2pInfo, WifiP2pGroup groupInfo)
            => _ = _promise.TrySetResult(groupInfo);

        void IWifiP2pListener.OnGroupCreationFailed(int reason)
            => _ = _promise.TrySetException(new InvalidOperationException($"Group creation failed (reason={reason}"));

        public TaskAwaiter<WifiP2pGroup> GetAwaiter()
            => _promise.Task.GetAwaiter();
    }
}
