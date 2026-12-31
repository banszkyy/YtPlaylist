using System.Net;
using HttpCache;

namespace YtPlaylist;

static class HttpClientFactory
{
    sealed class RateLimitHandler(int cooldownMs) : DelegatingHandler
    {
        DateTimeOffset lastRequestTime;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (lastRequestTime != default)
            {
                double ellapsedMilliseconds = (DateTimeOffset.UtcNow - lastRequestTime).TotalMilliseconds;
                if (ellapsedMilliseconds < cooldownMs)
                {
                    await Task.Delay(cooldownMs - (int)Math.Max(0, ellapsedMilliseconds), cancellationToken);
                }
            }

            lastRequestTime = DateTimeOffset.UtcNow;

            return await base.SendAsync(request, cancellationToken);
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (lastRequestTime != default)
            {
                double ellapsedMilliseconds = (DateTimeOffset.UtcNow - lastRequestTime).TotalMilliseconds;
                if (ellapsedMilliseconds < cooldownMs)
                {
                    Thread.Sleep(cooldownMs - (int)Math.Max(0, ellapsedMilliseconds));
                }
            }

            lastRequestTime = DateTimeOffset.UtcNow;

            return base.Send(request, cancellationToken);
        }
    }

    public static HttpClient Create(string name, IRequestCache? cache = null, HarLogger? logger = null, Action<HttpClient>? clientConfig = null, Action<SocketsHttpHandler>? handlerConfig = null, int cooldownMs = 0)
    {
        SocketsHttpHandler socketsHttpHandler = new()
        {
            AutomaticDecompression = DecompressionMethods.All,
        };
        handlerConfig?.Invoke(socketsHttpHandler);
        HttpMessageHandler h = socketsHttpHandler;

        if (logger is not null)
        {
            HarLogger.HarPageLogger v = logger.BeginPage(name);
            v.InnerHandler = h;
            h = v;
        }

        if (cooldownMs > 0)
        {
            h = new RateLimitHandler(cooldownMs)
            {
                InnerHandler = h
            };
        }

        if (cache is not null)
        {
            h = new CacheHandler(cache)
            {
                InnerHandler = h
            };
        }

        var res = new HttpClient(h);
        clientConfig?.Invoke(res);
        return res;
    }
}