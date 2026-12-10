using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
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
        }).ConfigurePrimaryHttpMessageHandler(CreateBaseHandler);

        services.AddHttpClient(HttpClientNames.XboxDownload, client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            client.DefaultRequestHeaders.Add("X-Organization", nameof(XboxDownload));
            client.DefaultRequestHeaders.Add("X-Author", "Devil");
            client.BaseAddress = new Uri(UpdateService.Website);
        }).ConfigurePrimaryHttpMessageHandler(CreateBaseHandler);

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
        }).ConfigurePrimaryHttpMessageHandler(CreateSpeedTestHandler);

        services.AddSingleton<HttpClientHelper>();

        return services.BuildServiceProvider();
    }

    private static HttpMessageHandler CreateBaseHandler() => new DirectIpRoutingHandler(
        CreateDefaultHandler(),
        CreateDirectIpHandler(),
        CreateDirectIpHandler(ignoreCertificateValidation: true));

    private static SocketsHttpHandler CreateDefaultHandler() => new()
    {
        UseCookies = false,
        EnableMultipleHttp2Connections = true,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        MaxConnectionsPerServer = 20,
        AllowAutoRedirect = true,
        UseProxy = true
    };

    private static SocketsHttpHandler CreateSpeedTestHandler()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            EnableMultipleHttp2Connections = true,
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.Zero,
            PooledConnectionIdleTimeout = TimeSpan.Zero,
            MaxConnectionsPerServer = 50,
            AllowAutoRedirect = false,
            UseProxy = false
        };

        handler.ConnectCallback = (context, token) =>
        {
            context.InitialRequestMessage.Options.TryGetValue(HttpClientHelper.TargetIpOption, out var requestedIp);
            return CreateNetworkStreamAsync(requestedIp, context.DnsEndPoint, token);
        };

        return handler;
    }

    private static SocketsHttpHandler CreateDirectIpHandler(bool ignoreCertificateValidation = false)
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.Zero,
            PooledConnectionIdleTimeout = TimeSpan.Zero,
            AllowAutoRedirect = false,
            UseProxy = false
        };
        if (ignoreCertificateValidation)
        {
            handler.SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            };
        }
        handler.ConnectCallback = (context, token) =>
        {
            if (!context.InitialRequestMessage.Options.TryGetValue(HttpClientHelper.TargetIpOption, out var ip))
                throw new InvalidOperationException("A direct IP address is required for this client.");

            return CreateNetworkStreamAsync(ip, context.DnsEndPoint, token);
        };
        return handler;
    }

    private static async ValueTask<Stream> CreateNetworkStreamAsync(IPAddress? ip, DnsEndPoint endPoint, CancellationToken token)
    {
        var socket = ip != null
            ? new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            : new Socket(SocketType.Stream, ProtocolType.Tcp)
        {
            NoDelay = true
        };
        try
        {
            if (ip != null)
                await socket.ConnectAsync(ip, endPoint.Port, token);
            else
                await socket.ConnectAsync(endPoint, token);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private sealed class DirectIpRoutingHandler(HttpMessageHandler defaultHandler, HttpMessageHandler directIpHandler, HttpMessageHandler insecureDirectIpHandler) : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _defaultInvoker = new(defaultHandler);
        private readonly HttpMessageInvoker _directIpInvoker = new(directIpHandler);
        private readonly HttpMessageInvoker _insecureDirectIpInvoker = new(insecureDirectIpHandler);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            !request.Options.TryGetValue(HttpClientHelper.TargetIpOption, out _)
                ? _defaultInvoker.SendAsync(request, cancellationToken)
                : request.Options.TryGetValue(HttpClientHelper.IgnoreCertificateValidationOption, out var ignoreCertificateValidation) && ignoreCertificateValidation
                    ? _insecureDirectIpInvoker.SendAsync(request, cancellationToken)
                    : _directIpInvoker.SendAsync(request, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _defaultInvoker.Dispose();
                _directIpInvoker.Dispose();
                _insecureDirectIpInvoker.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
