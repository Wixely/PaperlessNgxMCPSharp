using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using PaperlessNgxMCPSharp.Configuration;
using PaperlessNgxMCPSharp.Services;

namespace PaperlessNgxMCPSharp.Tests;

/// <summary>
/// Stands in for the Paperless REST API: records every request PaperlessService sends and
/// answers each with whatever the test queued, so no Paperless instance is needed.
/// </summary>
internal sealed class StubPaperless : HttpMessageHandler
{
    public const string BaseUrl = "http://127.0.0.1:5822/";

    private readonly Queue<HttpResponseMessage> _responses = new();

    public List<Recorded> Requests { get; } = [];

    public StubPaperless Reply(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        _responses.Enqueue(new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        return this;
    }

    public PaperlessService Service(Action<PaperlessOptions>? configure = null)
    {
        PaperlessOptions options = new() { BaseUrl = BaseUrl, ApiToken = "tok" };
        configure?.Invoke(options);
        return new PaperlessService(Options.Create(options), this);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new Recorded(
            request.Method,
            request.RequestUri!.PathAndQuery,
            request.Content?.Headers.ContentType?.ToString(),
            request.Content?.Headers.ContentLength,
            body));

        HttpResponseMessage response = _responses.Count > 0 ? _responses.Dequeue() : new HttpResponseMessage(HttpStatusCode.NoContent);
        response.RequestMessage = request;
        return response;
    }

    internal sealed record Recorded(HttpMethod Method, string Path, string? ContentType, long? ContentLength, string? Body);
}
