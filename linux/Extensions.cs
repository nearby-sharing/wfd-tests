using System.Net.NetworkInformation;

namespace wfd_linux;

internal static class Extensions
{
    public static string Format(this PhysicalAddress address)
        => string.Join(':', address.GetAddressBytes().Select(x => x.ToString("X2")));

    extension(Console)
    {
        public static async Task WaitForCancel()
        {
            TaskCompletionSource promise = new();
            Console.CancelKeyPress += OnCancelKeyPress;

            await promise.Task;

            Console.CancelKeyPress -= OnCancelKeyPress;

            void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                _ = promise.TrySetResult();
            }
        }
    }

    public static T Ref<T>(this T @this, out T value)
        => value = @this;
}
