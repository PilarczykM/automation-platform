using Worktime.Domain.Errors;

namespace Worktime.Api.Http;

public sealed class ApiDispatcher(IReadOnlyList<ApiRoute> routes, SessionStore sessions, ILogger<ApiDispatcher> logger)
{
    public const string ApiPrefix = "/api/";

    public IReadOnlyList<ApiRoute> Routes => routes;

    public async Task Handle(HttpContext context)
    {
        var session = new RequestSession(context, sessions);
        var path = context.Request.Path.Value ?? "";
        try
        {
            foreach (var route in routes)
            {
                if (route.Match(context.Request.Method, path) is not { } values)
                {
                    continue;
                }
                if (ApiRoutes.Authorize(route.Access, session.Current) is { } denied)
                {
                    throw denied;
                }
                await route.Handler(new ApiRequest(context, values, session));
                return;
            }
            throw AppError.NotFound(ErrorCodes.NotFound, "", "Zasób nie istnieje.");
        }
        catch (AppError e) when (!context.Response.HasStarted)
        {
            await Responses.WriteError(context, e);
        }
        catch (Exception e) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(e, "unexpected error {Method} {Path}", context.Request.Method, path);
            await Responses.WriteInternalError(context);
        }
    }
}
