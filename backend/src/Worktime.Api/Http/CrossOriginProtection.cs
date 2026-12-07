namespace Worktime.Api.Http;

public sealed class CrossOriginProtection(RequestDelegate next)
{
    public const string SecFetchSiteMessage = "cross-origin request detected from Sec-Fetch-Site header";
    public const string OriginMismatchMessage =
        "cross-origin request detected, and/or browser is out of date: Sec-Fetch-Site is missing, and Origin does not match Host";

    public async Task InvokeAsync(HttpContext context)
    {
        var rejection = Check(context.Request);
        if (rejection is null)
        {
            await next(context);
            return;
        }
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        await context.Response.WriteAsync(rejection + "\n");
    }

    public static string? Check(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        {
            return null;
        }
        var secFetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        switch (secFetchSite)
        {
            case "same-origin" or "none":
                return null;
            case "":
                break;
            default:
                return SecFetchSiteMessage;
        }
        var origin = request.Headers.Origin.ToString();
        if (origin.Length == 0)
        {
            return null;
        }
        if (Uri.TryCreate(origin, UriKind.Absolute, out var originUri) &&
            string.Equals(originUri.Authority, request.Host.Value, StringComparison.Ordinal))
        {
            return null;
        }
        return OriginMismatchMessage;
    }
}
