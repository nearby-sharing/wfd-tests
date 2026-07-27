# wfd_windows

Sample of how to establish out-of-band WiFiDirect connections on Windows.

> [!WARNING]
> This sample uses the same undocumented apis used by `CdpSvc` (see `cdp.dll`)

## Usage

Install [.NET 10 Sdk](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
```shell
cd windows

# Start autonomous group owner
# Allow connections from `02:00:00:00:00:00` using psk `12345678`
dotnet run -- GroupOwner 02:00:00:00:00:00 --psk 12345678

# Connect to autonomous GO as client
dotnet run -- Client 00:00:00:00:00:00 --ssid DIRECT-my-group --psk 12345678
```

## Debugging

Attach a debugger to `wlansvc`. The PID of `wlansvc` can be found using pwsh:

```pwsh
(Get-CimInstance Win32_Service -Filter "Name='wlansvc'").ProcessId
```

## License

This sample is licensed under the [MIT License](../LICENSE.txt).
