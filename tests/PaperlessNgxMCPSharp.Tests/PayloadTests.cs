using ModelContextProtocol;
using PaperlessNgxMCPSharp.Tools;
using Xunit;

namespace PaperlessNgxMCPSharp.Tests;

/// <summary>
/// The McpJson payloads must keep the shape the reflection-based serializer produced: member
/// order, omitted null members, escaping, and nulls kept inside arrays. The expected strings are
/// byte-for-byte what the pre-MCPFab build returned for the same Paperless responses.
/// </summary>
public sealed class PayloadTests
{
    private const string DocumentPage = """
        {"count":2,"next":"http://127.0.0.1:5822/api/documents/?page=2&page_size=25","previous":null,"results":[
          {"id":1,"title":"Café – doc 1 <&>","created":"2026-01-02","added":"2026-01-03T10:00:00Z",
           "modified":"2026-01-04T10:00:00Z","correspondent":null,"document_type":3,"storage_path":null,"tags":[1,2],
           "archive_serial_number":42,"original_file_name":"scan.pdf","archived_file_name":null,"content":"ignored"}]}
        """;

    [Fact]
    public async Task AListOfDocumentsKeepsItsShape()
    {
        StubPaperless paperless = new StubPaperless().Reply(DocumentPage);

        string payload = await DocumentTools.ListDocuments(paperless.Service());

        // A regular literal, not a raw one: C# decodes \uXXXX even inside raw strings, and the
        // escapes themselves are part of what is being pinned.
        Assert.Equal(
            "{\"count\":2,\"next\":\"http://127.0.0.1:5822/api/documents/?page=2\\u0026page_size=25\",\"results\":[{\"id\":1,\"title\":\"Caf\\u00E9 \\u2013 doc 1 \\u003C\\u0026\\u003E\",\"created\":\"2026-01-02\",\"added\":\"2026-01-03T10:00:00Z\",\"modified\":\"2026-01-04T10:00:00Z\",\"document_type\":3,\"tags\":[1,2],\"archive_serial_number\":\"42\",\"original_file_name\":\"scan.pdf\"}]}",
            payload);
        Assert.Equal("/api/documents/?page=1&page_size=25", Assert.Single(paperless.Requests).Path);
    }

    [Fact]
    public async Task ANullTagStaysInPlace()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"count":1,"results":[{"id":1,"tags":[1,null,3]}]}""");

        string payload = await DocumentTools.ListDocuments(paperless.Service());

        Assert.Equal("""{"count":1,"results":[{"id":1,"tags":[1,null,3]}]}""", payload);
    }

    [Fact]
    public async Task ContentIsReturnedWithItsLength()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"id":2,"title":"Café – doc 2 <&>","content":"short ü"}""");

        string payload = await DocumentTools.GetDocumentContent(paperless.Service(), 2);

        Assert.Equal(
            "{\"id\":2,\"title\":\"Caf\\u00E9 \\u2013 doc 2 \\u003C\\u0026\\u003E\",\"length\":7,\"truncated\":false,\"content\":\"short \\u00FC\"}",
            payload);
    }

    [Fact]
    public async Task LongContentIsTruncated()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"id":1,"content":"abcdef"}""");

        string payload = await DocumentTools.GetDocumentContent(paperless.Service(o => o.MaxInlineContentBytes = 4), 1);

        Assert.Equal("""{"id":1,"length":6,"truncated":true,"content":"abcd"}""", payload);
    }

    [Fact]
    public async Task ATagAlreadyPresentIsReported()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"id":1,"tags":[1,2]}""");

        string payload = await DocumentTools.AddDocumentTag(paperless.Service(o => o.ReadOnly = false), 1, 2);

        Assert.Equal("""{"id":1,"tagId":2,"alreadyPresent":true}""", payload);
        Assert.Single(paperless.Requests);
    }

    [Fact]
    public async Task ADeletionIsConfirmed()
    {
        StubPaperless paperless = new();

        string payload = await MetadataTools.DeleteMetadata(
            paperless.Service(o => { o.ReadOnly = false; o.AllowDelete = true; }), "storage_paths", 4);

        Assert.Equal("""{"deleted":true,"collection":"storage_paths","id":4}""", payload);
        Assert.Equal("/api/storage_paths/4/", Assert.Single(paperless.Requests).Path);
    }

    [Fact]
    public async Task APaperlessErrorCarriesItsStatusAndBody()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"detail":"No Document matches the given query."}""", System.Net.HttpStatusCode.NotFound);

        McpException error = await Assert.ThrowsAsync<McpException>(() => DocumentTools.GetDocument(paperless.Service(), 999));

        Assert.Equal(
            """Paperless API returned 404 Not Found for GET http://127.0.0.1:5822/api/documents/999/. Body: {"detail":"No Document matches the given query."}""",
            error.Message);
    }
}
