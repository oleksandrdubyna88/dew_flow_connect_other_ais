namespace CoaiServer;

/// <summary>Choosing which models a vendor offers, without signing in to the machine.</summary>
public static class ModelListEndpoints
{
    public static void MapModelListEndpoints(
        this WebApplication app, VendorCatalogHost catalog, RemoteManagement management, CallerFilter gate, Action<string> log)
    {
        app.MapPut("/api/vendors/{id}/models", (HttpContext ctx, string id, ModelListRequestDto request) =>
                Answer(catalog.SaveModels(id, request.Models ?? [], request.Revision ?? string.Empty), id, ctx.CallerOf(), log))
            .RequireCaller(gate)
            .AddEndpointFilter(new RemoteManagementFilter(management, "changing the offered models"));
    }

    private static IResult Answer(ModelSave save, string id, Caller caller, Action<string> log) => save switch
    {
        ModelSave.Saved saved => Done(saved, id, caller, log),
        ModelSave.Stale stale => Conflict("the model lists changed after you opened them; look at the list and save again", "stale_revision", stale.Now, id),
        ModelSave.FileInvalid invalid => Conflict($"{invalid.Why}. Repair vendors.json on the server first; nothing was saved", "file_invalid", VendorCatalog.Empty, id),
        ModelSave.Refused refused => Refusal.Json(refused.Why, StatusCodes.Status400BadRequest),
        ModelSave.NotWritten failed => Refusal.Json($"{failed.Why}. Nothing was changed", StatusCodes.Status500InternalServerError),
        _ => Refusal.Json("there is no such vendor here", StatusCodes.Status404NotFound),
    };

    private static IResult Done(ModelSave.Saved saved, string id, Caller caller, Action<string> log)
    {
        var models = ModelsOf(saved.Now, id);
        log($"models of {saved.Now.Find(id)?.Id} changed by {caller.Email}: [{string.Join(", ", saved.Before)}] -> [{string.Join(", ", models)}]");

        return Results.Json(new ModelListDto(models, saved.Now.Revision), ServerJsonContext.Default.ModelListDto);
    }

    private static IResult Conflict(string error, string reason, VendorCatalog now, string id) => Results.Json(
        new ModelListConflictDto(error, reason, ModelsOf(now, id), now.Revision),
        ServerJsonContext.Default.ModelListConflictDto,
        statusCode: StatusCodes.Status409Conflict);

    private static IReadOnlyList<string> ModelsOf(VendorCatalog catalog, string id) => catalog.Find(id)?.Models ?? [];
}
