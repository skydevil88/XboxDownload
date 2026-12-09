using Microsoft.Extensions.DependencyInjection;
using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using XboxDownload.Helpers.Network;
using XboxDownload.Services;

namespace XboxDownload;

public static class Setup
{
    public static IServiceProvider ConfigureServices()
    {
        var userAgent = $"{nameof(XboxDownload)}/" +
            $"{Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version} " +
            $"(+{UpdateService.Project})";

        var services = new ServiceCollection();

        services.AddHttpClient(HttpClientNames.Default, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        }).ConfigurePrimaryHttpMessageHandler(() => CreateBaseHandler());

        services.AddHttpClient(HttpClientNames.XboxDownload, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            client.DefaultRequestHeaders.Add("X-Organization", nameof(XboxDownload));
            client.DefaultRequestHeaders.Add("X-Author", "Devil");
            client.BaseAddress = new Uri(UpdateService.Website);
        }).ConfigurePrimaryHttpMessageHandler(() => CreateBaseHandler());

        services.AddHttpClient(HttpClientNames.SpeedTest, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true,
                MustRevalidate = true
            };
            client.DefaultRequestHeaders.Pragma.ParseAdd("no-cache");
        }).ConfigurePrimaryHttpMessageHandler(() => CreateBaseHandler(isSpeedTest: true));

        services.AddSingleton<HttpClientHelper>();

        return services.BuildServiceProvider();
    }

    private static SocketsHttpHandler CreateBaseHandler(bool isSpeedTest = false)
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            EnableMultipleHttp2Connections = true,
            AutomaticDecompression = isSpeedTest ? DecompressionMethods.None : DecompressionMethods.All,
            PooledConnectionLifetime = isSpeedTest ? TimeSpan.Zero : TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = isSpeedTest ? TimeSpan.Zero : TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = isSpeedTest ? 50 : 20,
            AllowAutoRedirect = !isSpeedTest,
            UseProxy = !isSpeedTest
        };

        if (isSpeedTest)
        {
            handler.ConnectCallback = async (context, token) =>
            {
                context.InitialRequestMessage.Options.TryGetValue(HttpClientHelper.SpeedTestIpOption, out var requestedIp);
                var socket = requestedIp != null
                    ? new Socket(requestedIp.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                    : new Socket(SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true
                };

                try
                {
                    if (requestedIp != null)
                        await socket.ConnectAsync(requestedIp, context.DnsEndPoint.Port, token);
                    else
                        await socket.ConnectAsync(context.DnsEndPoint, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            };
        }

        return handler;
    }
}
