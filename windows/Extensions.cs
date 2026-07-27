using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Xml.Linq;
using Windows.Win32.Foundation;

namespace wfd_windows;

internal static class Extensions
{
    public static WIN32_ERROR AsWin32Error(this uint value)
        => (WIN32_ERROR)value;

    public static void ThrowOnError(this WIN32_ERROR error)
    {
        if (error == WIN32_ERROR.ERROR_SUCCESS)
            return;

        throw new Win32Exception((int)error);
    }

    public static string Format(this PhysicalAddress address)
        => string.Join(':', address.GetAddressBytes().Select(x => x.ToString("X2")));

    public static string MinifyXml(this string xml)
        => XDocument.Parse(xml, LoadOptions.None).ToString(SaveOptions.DisableFormatting);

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
