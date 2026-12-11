using System.Net;
using System.Net.Sockets;
using ProofCV.Application.Verification;

namespace ProofCV.Infrastructure.Integrations.LinkCheck;

// ======[ SafeHttpClientFactory ]=========
// Resolves DNS itself, rejects every non-public address, then connects to the validated IP only (stops DNS rebinding).
public static class SafeHttpClientFactory
{
    public static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None, ConnectTimeout = TimeSpan.FromSeconds(5),
        ConnectCallback = async (ctx, ct) =>
        {
            var addrs = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            if (addrs.Length == 0 || addrs.Any(a => !IpAddressGuard.IsPublic(a))) throw new HttpRequestException("Blocked address");
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try { await socket.ConnectAsync(addrs, ctx.DnsEndPoint.Port, ct); return new NetworkStream(socket, ownsSocket: true); }
            catch { socket.Dispose(); throw; }
        }
    };
}
