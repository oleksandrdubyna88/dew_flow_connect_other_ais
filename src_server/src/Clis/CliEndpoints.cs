namespace CoaiServer;

/// <summary>Updating a vendor CLI of this server, and going back to the version before.</summary>
public static class CliEndpoints
{
    public static void MapCliEndpoints(this WebApplication app, CliUpdates clis, RemoteManagement management, CallerFilter gate)
    {
        foreach (var kind in (string[])[CliUpdates.Update, CliUpdates.Back])
        {
            app.MapPost($"/api/clis/{{runtime}}/{kind}", (HttpContext ctx, string runtime) => Answer(clis, runtime, kind, ctx.CallerOf()))
                .RequireCaller(gate)
                .AddEndpointFilter(new RemoteManagementFilter(management, "changing a CLI of this server"));
        }
    }

    /// <summary>The caller names a CLI and nothing else: no version, no address and no command can be sent here.</summary>
    private static IResult Answer(CliUpdates clis, string runtime, string kind, Caller caller) =>
        CliUpdates.Named(runtime) is not { } cli
            ? Refusal.Json("this server runs claude, codex and antigravity, and no other CLI", StatusCodes.Status404NotFound)
            : clis.Start(cli, kind, caller.Email) switch
            {
                CliStart.Begun begun => Results.Json(begun.Operation, ServerJsonContext.Default.CliOperationDto, statusCode: StatusCodes.Status202Accepted),
                CliStart.Busy busy => Conflict("another CLI change runs on this server; one at a time", busy.Running),
                CliStart.Impossible no => Conflict(no.Why, null),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError),
            };

    private static IResult Conflict(string why, CliOperationDto? running) =>
        Results.Json(new CliConflictDto(why, running), ServerJsonContext.Default.CliConflictDto, statusCode: StatusCodes.Status409Conflict);
}
