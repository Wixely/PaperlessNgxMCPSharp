using DnaX.MCPFab;
using Microsoft.Extensions.DependencyInjection;
using PaperlessNgxMCPSharp.Configuration;
using PaperlessNgxMCPSharp.Services;

namespace PaperlessNgxMCPSharp;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        // Content root, the config chain, Kestrel binding, Windows service detection, Serilog,
        // authentication, /healthz, exception handlers and the shutdown path all come from
        // MCPFab. What remains below is only what is actually specific to this server.
        McpFabBuilder builder = McpFabHost.CreateBuilder(
            args,
            new McpFabProduct("PaperlessNgxMCPSharp", "PAPERLESSMCP_", DefaultPort: 5708, LogFilePrefix: "paperlessmcp"));

        builder.Services
            .AddOptions<PaperlessOptions>()
            .Bind(builder.Configuration.GetSection(PaperlessOptions.SectionName));
        builder.Services.AddSingleton<PaperlessService>();

        // Every tool parameter is a string, number or bool, which the SDK's own source-generated
        // context already covers, so no extra JsonSerializerContext is needed for the schemas.
        builder.Mcp
            .WithTools<Tools.DocumentTools>()
            .WithTools<Tools.MetadataTools>()
            .WithTools<Tools.SearchTools>();

        builder
            .Banner((services, banner) =>
            {
                PaperlessService paperless = services.GetRequiredService<PaperlessService>();
                banner.Line("Read-only", paperless.IsReadOnly.ToString());
                banner.Line("Allow delete", paperless.Options.AllowDelete.ToString());
                banner.Line("Uploads enabled", paperless.Options.EnableUploads.ToString());
                banner.Line("Downloads enabled", paperless.Options.EnableDownloads.ToString());
                banner.Line("Paperless base", paperless.Options.BaseUrl);
            })
            .Health(services =>
            {
                PaperlessService paperless = services.GetRequiredService<PaperlessService>();
                return McpJson.Object()
                    .Set("path", builder.Server.Path)
                    .Set("readOnly", paperless.IsReadOnly)
                    .Set("allowDelete", paperless.Options.AllowDelete);
            });

        return await builder.Build().RunAsync().ConfigureAwait(false);
    }
}
