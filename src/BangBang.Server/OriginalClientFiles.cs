using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace BangBang.Server;

/// <summary>Hosts copied public art/client only; does not proxy Python or serve its web root.</summary>
internal sealed class OriginalClientFiles : IDisposable
{
    private readonly string _projectRoot;
    private readonly PhysicalFileProvider _provider;
    private readonly PhysicalFileProvider _html5Provider;
    private PhysicalFileProvider? _webRootHtml5Provider;
    private readonly string _indexHtml;
    private readonly FileExtensionContentTypeProvider _types = new();
    public string ContentSecurityPolicy { get; }

    public OriginalClientFiles(string projectRoot)
    {
        _projectRoot = projectRoot;
        string clientRoot = Path.Combine(projectRoot, "client", "www");
        string html5Root = Path.Combine(clientRoot, "html5");
        string index = Path.Combine(html5Root, "index.html");
        if (!File.Exists(index)) throw new InvalidDataException("Run tools/Import-Client.ps1 to install the original JavaScript client.");
        string originalHtml = File.ReadAllText(index);
        _indexHtml = Regex.Replace(originalHtml, "<title>.*?</title>", "<title>" + System.Net.WebUtility.HtmlEncode(GameBrand.Name) + "</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var map = Regex.Match(originalHtml, "<script[^>]*type=\"importmap\"[^>]*>(.*?)</script>", RegexOptions.Singleline);
        if (!map.Success) throw new InvalidDataException("Original client importmap missing.");
        // HTML parser normalizes CRLF before CSP hashes are checked.
        string hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(map.Groups[1].Value.Replace("\r\n", "\n"))));
        ContentSecurityPolicy = $"default-src 'self'; script-src 'self' 'sha256-{hash}' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; media-src 'self' blob:; connect-src 'self'; worker-src 'self' blob:; frame-ancestors 'none'; object-src 'none'; base-uri 'none'";
        _types.Mappings[".swf"] = "application/x-shockwave-flash";
        _types.Mappings[".map"] = "application/octet-stream";
        _types.Mappings[".wasm"] = "application/wasm";
        _provider = new PhysicalFileProvider(clientRoot);
        _html5Provider = new PhysicalFileProvider(html5Root);
    }

    public void Use(WebApplication app, bool disableDevLab = false)
    {
        app.Use(async (ctx, next) =>
        {
            if (disableDevLab && ctx.Request.Path.StartsWithSegments("/dev-lab"))
            {
                ctx.Response.StatusCode = 404;
                return;
            }
            if (ctx.Request.Path == "/" || ctx.Request.Path == "/index.html")
            {
                ctx.Response.ContentType = "text/html; charset=utf-8";
                ctx.Response.Headers.CacheControl = "no-cache";
                await ctx.Response.WriteAsync(_indexHtml, ctx.RequestAborted); return;
            }
            if (ctx.Request.Path == "/html5" || ctx.Request.Path == "/html5/" || ctx.Request.Path == "/html5/index.html")
            {
                ctx.Response.Redirect("/" + ctx.Request.QueryString.Value);
                return;
            }
            if (ctx.Request.Path.StartsWithSegments("/rez") && Path.GetExtension(ctx.Request.Path.Value)?.ToLowerInvariant() is not
                (".png" or ".jpg" or ".webp" or ".swf" or ".mp3" or ".map"))
            { ctx.Response.StatusCode = 404; return; }
            await next(ctx);
        });
        string? webRootHtml5 = new[]
        {
            string.IsNullOrWhiteSpace(app.Environment.WebRootPath) ? null : Path.Combine(app.Environment.WebRootPath, "html5"),
            Path.Combine(AppContext.BaseDirectory, "wwwroot", "html5"),
            Path.Combine(_projectRoot, "src", "BangBang.Server", "wwwroot", "html5")
        }.FirstOrDefault(p => p is not null && Directory.Exists(p));
        if (webRootHtml5 is not null)
        {
            _webRootHtml5Provider = new PhysicalFileProvider(webRootHtml5);
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = _webRootHtml5Provider,
                OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
            }); // Serve C# html5 overrides at root '/' so browser URL stays clean without '/html5/'.
        }
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
        }); // C# adapter overrides under '/html5/' and explicit '/dev-lab/'.
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = _html5Provider,
            ContentTypeProvider = _types,
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
        }); // Serve original client html5 files at root '/' without mutating client/www.
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = _provider });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = _provider,
            ContentTypeProvider = _types,
            OnPrepareResponse = ctx =>
            {
                bool isImmutableArt = ctx.Context.Request.Path.StartsWithSegments("/rez");
                ctx.Context.Response.Headers.CacheControl = isImmutableArt ? "public, max-age=86400" : "no-cache";
            }
        });
    }

    public void Dispose()
    {
        _webRootHtml5Provider?.Dispose();
        _html5Provider.Dispose();
        _provider.Dispose();
    }
}
