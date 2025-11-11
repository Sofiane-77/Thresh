using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.Logging;

using Thresh.Abstractions;
using Thresh.Core.Observability;

namespace Thresh.Core.Handlers;

public sealed class LcuAuthHandler : DelegatingHandler
{
    private readonly ILockfileWatcher _watcher;
    private readonly ILogger<LcuAuthHandler> _log;

    public LcuAuthHandler(ILockfileWatcher watcher, ILogger<LcuAuthHandler> log)
    { _watcher = watcher; _log = log; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RequestUri is null)
        {
            throw new InvalidOperationException("Request URI must be set before sending through LcuAuthHandler.");
        }

        var creds = await _watcher.GetCurrentAsync(ct);

        var targetUri = ResolveAndValidateTargetUri(request.RequestUri, creds);
        request.RequestUri = targetUri;
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", creds.BasicAuthValue);

        using var _ = _log.BeginScope(new Dictionary<string, object?>
        { ["method"] = request.Method.Method, ["path"] = request.RequestUri.AbsolutePath });

        _log.LogDebug(LogEvents.HttpStart, "HTTP → {Method} {Path}", request.Method, request.RequestUri.PathAndQuery);
        var res = await base.SendAsync(request, ct);
        _log.LogDebug(LogEvents.HttpStop, "HTTP ← {Status}", (int)res.StatusCode);
        return res;
    }

    private static Uri ResolveAndValidateTargetUri(Uri requestUri, LcuCredentials creds)
    {
        if (!requestUri.IsAbsoluteUri)
        {
            return new Uri(creds.BaseAddress, requestUri);
        }

        var isLoopback = IPAddress.TryParse(requestUri.Host, out var ip)
            ? IPAddress.IsLoopback(ip)
            : string.Equals(requestUri.Host, "localhost", StringComparison.OrdinalIgnoreCase);

        var isSafeAbsoluteTarget = isLoopback
            && string.Equals(requestUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && requestUri.Port == creds.Port;

        if (!isSafeAbsoluteTarget)
        {
            throw new InvalidOperationException(
                $"Unsafe absolute URI '{requestUri}' blocked. Thresh enforces LCU-authenticated absolute requests to HTTPS loopback addresses on the active lockfile port.");
        }

        return requestUri;
    }
}
