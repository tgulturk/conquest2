namespace Conquest.Api;

/// <summary>
/// Serves the built React app from wwwroot, for hosts that run a single container (docs/RENDER.md).
/// Without a wwwroot/index.html nothing here is active: in development Vite serves the app, and in the
/// Compose deployment Caddy does, with the same rules as below.
/// </summary>
public static class Frontend
{
    public static bool UseFrontend(this WebApplication app)
    {
        if (!app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists)
        {
            return false;
        }

        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.StrictTransportSecurity = "max-age=31536000";
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            return next(context);
        });

        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = file =>
            {
                var path = file.Context.Request.Path;
                // File names under /static carry a content hash. Pictures keep theirs when replaced, so they are
                // kept for a day and then checked again, which downloads nothing unless the file changed.
                if (path.StartsWithSegments("/static"))
                {
                    file.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                }
                else if ((path.StartsWithSegments("/assets") || path.StartsWithSegments("/map"))
                    && path.Value!.EndsWith(".webp", StringComparison.Ordinal))
                {
                    file.Context.Response.Headers.CacheControl = "public, max-age=86400, stale-while-revalidate=2592000";
                }
            },
        });

        // Routing would otherwise run first, match the fallback, and the files would never be served.
        app.UseRouting();

        return true;
    }

    /// <summary>Addresses of screens get the app; a missing picture or API route stays a 404.</summary>
    public static void MapFrontendFallback(this WebApplication app) =>
        app.MapFallback("{**path}", (HttpContext context, IWebHostEnvironment environment) =>
        {
            var path = context.Request.Path;
            if (!HttpMethods.IsGet(context.Request.Method)
                || path.StartsWithSegments("/api")
                || path.StartsWithSegments("/hubs")
                || path.StartsWithSegments("/assets")
                || path.StartsWithSegments("/static"))
            {
                return Results.NotFound();
            }

            var index = environment.WebRootFileProvider.GetFileInfo("index.html");
            return Results.Stream(index.CreateReadStream(), "text/html; charset=utf-8");
        }).ExcludeFromDescription();
}
