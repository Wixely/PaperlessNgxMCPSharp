using System.Text.Json.Nodes;
using PaperlessNgxMCPSharp.Tools;
using Xunit;

namespace PaperlessNgxMCPSharp.Tests;

/// <summary>
/// Request bodies used to go through JsonContent.Create(object), which serialises by reflection.
/// The trimmed build disables reflection-based serialisation - and so does this test project,
/// under the same policy - so these fail on that code with "Reflection-based serialization has
/// been disabled". The bodies are now written from JsonNode.
/// </summary>
public sealed class RequestBodyTests
{
    [Fact]
    public async Task ANoteIsPostedAsJson()
    {
        StubPaperless paperless = new StubPaperless().Reply("""[{"id":2,"note":"nöte"}]""");

        await DocumentTools.AddDocumentNote(paperless.Service(o => o.ReadOnly = false), 1, "nöte \"q\"");

        StubPaperless.Recorded sent = Assert.Single(paperless.Requests);
        Assert.Equal(HttpMethod.Post, sent.Method);
        Assert.Equal("/api/documents/1/notes/", sent.Path);
        Assert.Equal("application/json; charset=utf-8", sent.ContentType);
        Assert.Equal("nöte \"q\"", JsonNode.Parse(sent.Body!)!["note"]!.GetValue<string>());
    }

    [Fact]
    public async Task ABodyIsSentWithItsLength()
    {
        // JsonContent streamed the body chunked; a body with a Content-Length is what every
        // server in front of Paperless accepts.
        StubPaperless paperless = new StubPaperless().Reply("{}");

        await MetadataTools.UpdateMetadata(paperless.Service(o => o.ReadOnly = false), "tags", 4, """{"name":"m"}""");

        StubPaperless.Recorded sent = Assert.Single(paperless.Requests);
        Assert.Equal(sent.Body!.Length, sent.ContentLength);
    }

    [Fact]
    public async Task AnUpdateSendsOnlyTheSuppliedFields()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"id":1}""");

        await DocumentTools.UpdateDocument(
            paperless.Service(o => o.ReadOnly = false),
            1,
            title: "T",
            tagIdsJson: "[1, 2]",
            clearCorrespondent: true,
            documentTypeId: 4);

        StubPaperless.Recorded sent = Assert.Single(paperless.Requests);
        Assert.Equal(HttpMethod.Patch, sent.Method);
        Assert.Equal("""{"title":"T","tags":[1,2],"correspondent":null,"document_type":4}""", sent.Body);
    }

    [Fact]
    public async Task AddingATagKeepsTheOthers()
    {
        StubPaperless paperless = new StubPaperless()
            .Reply("""{"id":1,"tags":[1,2]}""")
            .Reply("""{"id":1,"tags":[1,2,3]}""");

        await DocumentTools.AddDocumentTag(paperless.Service(o => o.ReadOnly = false), 1, 3);

        Assert.Equal(2, paperless.Requests.Count);
        Assert.Equal("""{"tags":[1,2,3]}""", paperless.Requests[1].Body);
    }

    [Fact]
    public async Task ABulkEditCarriesItsParameters()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"result":"OK"}""");

        await DocumentTools.BulkEditDocuments(paperless.Service(o => o.ReadOnly = false), "[1,2]", "add_tag", """{"tag":3}""");

        Assert.Equal("""{"documents":[1,2],"method":"add_tag","parameters":{"tag":3}}""", Assert.Single(paperless.Requests).Body);
    }

    [Fact]
    public async Task ACreatedTagMapsItsMatchingAlgorithm()
    {
        StubPaperless paperless = new StubPaperless().Reply("""{"id":77}""");

        await MetadataTools.CreateTag(paperless.Service(o => o.ReadOnly = false), "t", colour: "#aabbcc", matchingAlgorithm: "regex", match: "^x");

        Assert.Equal(
            """{"name":"t","is_insensitive":true,"color":"#aabbcc","match":"^x","matching_algorithm":4}""",
            Assert.Single(paperless.Requests).Body);
    }
}
