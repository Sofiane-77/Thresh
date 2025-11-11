using System.Net.Http;

namespace Thresh.Abstractions;

/// <summary>
/// Provides access to League Client HTTP APIs with resilient transport behavior.
/// </summary>
public interface ILcuHttpClient
{
    /// <summary>
    /// Sends a GET request to an LCU API path and deserializes the JSON response.
    /// Prefer relative LCU paths (for example <c>/lol-summoner/v1/current-summoner</c>).
    /// </summary>
    /// <typeparam name="T">Response payload type.</typeparam>
    /// <param name="path">LCU path, typically relative.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<T?> GetAsync<T>(string path, CancellationToken ct = default);

    /// <summary>
    /// Sends an HTTP request through the configured LCU pipeline.
    /// </summary>
    /// <remarks>
    /// Thresh intentionally enforces a strict destination policy for LCU-authenticated requests:
    /// relative request URIs are rebased to the active lockfile-derived LCU base address,
    /// while absolute request URIs are accepted only when they target HTTPS loopback on the
    /// active lockfile port. Unsafe absolute URIs are rejected to prevent credential leakage.
    /// </remarks>
    /// <param name="request">Request message to send.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct = default);
}
