using ModelContextProtocol;
using PaperlessNgxMCPSharp.Tools;
using Xunit;

namespace PaperlessNgxMCPSharp.Tests;

/// <summary>
/// The guards must refuse before anything reaches Paperless. MCPFab surfaces McpException as
/// tool_refused with this message, so the wording is what the caller acts on.
/// </summary>
public sealed class SafetyTests
{
    [Fact]
    public async Task WritesAreRefusedByDefault()
    {
        StubPaperless paperless = new();

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => DocumentTools.AddDocumentNote(paperless.Service(), 1, "x"));

        Assert.Equal(
            "MCP tool 'add_document_note' is blocked by server configuration. Set Paperless:ReadOnly=false to allow writes.",
            error.Message);
        Assert.Empty(paperless.Requests);
    }

    [Fact]
    public async Task DeletesNeedAllowDeleteAsWell()
    {
        StubPaperless paperless = new();

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => DocumentTools.DeleteDocument(paperless.Service(o => o.ReadOnly = false), 3));

        Assert.Equal(
            "MCP tool 'delete_document' requires Paperless:AllowDelete=true (in addition to Paperless:ReadOnly=false).",
            error.Message);
        Assert.Empty(paperless.Requests);
    }

    [Fact]
    public async Task ABulkDeleteNeedsAllowDelete()
    {
        StubPaperless paperless = new();

        await Assert.ThrowsAsync<McpException>(
            () => DocumentTools.BulkEditDocuments(paperless.Service(o => o.ReadOnly = false), "[1]", "DELETE"));

        Assert.Empty(paperless.Requests);
    }

    [Fact]
    public async Task DisabledDownloadsAreRefused()
    {
        StubPaperless paperless = new();

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => DocumentTools.DownloadDocumentInline(paperless.Service(o => o.EnableDownloads = false), 1));

        Assert.Equal("Download tools are disabled by server configuration.", error.Message);
        Assert.Empty(paperless.Requests);
    }

    [Theory]
    [InlineData("[1, \"x\"]", "tagIdsJson must contain only integers.")]
    [InlineData("{\"a\":1}", "tagIdsJson must be a JSON array of integers.")]
    public async Task TagIdsMustBeIntegers(string tagIdsJson, string message)
    {
        StubPaperless paperless = new();

        McpException error = await Assert.ThrowsAsync<McpException>(
            () => DocumentTools.UpdateDocument(paperless.Service(o => o.ReadOnly = false), 1, tagIdsJson: tagIdsJson));

        Assert.Equal(message, error.Message);
        Assert.Empty(paperless.Requests);
    }
}
