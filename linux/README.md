# wfd_linux

Sample of how to connect to an autonomous WiFiDirect GO on Windows out-of-band.

> [!WARNING]
> This sample uses the `wpa_supplicant` dbus api and therefore has to be run using `sudo`.

## Usage

Install [.NET 10 Sdk](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

```shell
cd linux

# Connect to autonomous GO as client
dotnet run -- Client 00:00:00:00:00:00 --ssid DIRECT-my-group --psk 12345678
```

## Monitoring

```shell
sudo ip link add nlmon0 type nlmon
sudp ip link set dev nlmon0 up
sudo wireshark
```

## Logging

```shell
sudo wpa_cli log_level debug
sudo journalctl -u wpa_supplicant -f
```

## License

This sample is licensed under the [MIT License](../LICENSE.txt).
