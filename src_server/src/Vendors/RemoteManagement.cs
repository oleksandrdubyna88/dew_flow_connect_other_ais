namespace CoaiServer;

/// <summary>Whether, and by whom, this server may be changed from outside its machine (issue #1292).</summary>
/// <remarks>
/// <para>Two conditions, decided here and nowhere else. The operator switches it on for the host (<c>Coai:RemoteManagement</c>, off unless
/// set), so that an update of the server never gives anybody a new right. And the caller is one of <c>Coai:Admins</c>: the owner's decision of
/// 2027-01-02, with no second list.</para>
/// </remarks>
public sealed class RemoteManagement(bool switchedOn, VendorCatalogHost catalog, CliUpdates clis)
{
    private const string Off = "This server is changed only on its own machine. An operator can allow it with Coai:RemoteManagement=true.";

    private static bool MayManage(Caller caller) => caller.IsAdmin;

    /// <summary>Null when <paramref name="caller"/> may change this server; otherwise the 403 that names the setting to ask for.</summary>
    public IResult? RefusalFor(Caller caller, string what) =>
        !MayManage(caller) ? AdminOnly.RefusalFor(caller, what)
        : switchedOn ? null
        : Refusal.Json(Off, StatusCodes.Status403Forbidden);

    /// <summary>The same answer for the catalog, so that a page draws no button that would be refused. The reason is for admins only.</summary>
    public ManageDto For(Caller caller)
    {
        if (!MayManage(caller))
        {
            return new ManageDto(false, string.Empty, false, string.Empty);
        }

        var (models, programs) = switchedOn ? (catalog.Unwritable, clis.NotSetUp) : (Off, Off);

        return new ManageDto(models.Length == 0, models, programs.Length == 0, programs, clis.Previous(), clis.Operation);
    }
}

/// <summary>A route that changes this server: <see cref="RemoteManagement"/>'s decision, applied before the handler.</summary>
public sealed class RemoteManagementFilter(RemoteManagement management, string what) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        management.RefusalFor(context.HttpContext.CallerOf(), what) ?? await next(context);
}
