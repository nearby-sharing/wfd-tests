# wfd_android

Sample of how to connect to an autonomous Wifip2p GO on Windows out-of-band.

## Usage

Install [.NET 10 Sdk](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)   

```shell
cd android

dotnet workload restore
dotnet run
```

## Logging

```shell
adb shell cmd wifi set-verbose-logging enabled
```

## License

This sample is licensed under the [MIT License](../LICENSE.txt).
