namespace DroneAid.Barcelona.Api.Security;

/// <summary>
/// What a person may do. Endpoints ask for one permission (<c>[Authorize(Policy = Permissions.X)]</c>); a role is a set
/// of permissions; a single account can be given extra ones or have some taken away. Nothing is allowed unless a
/// permission grants it.
/// </summary>
public static class Permissions
{
    public const string DronesView = "drones.view";
    public const string DronesEdit = "drones.edit";
    public const string StockView = "stock.view";
    public const string StockManage = "stock.manage";
    public const string UsersManage = "users.manage";
    public const string DonorLinksManage = "donor-links.manage";
    public const string OrderListView = "order-list.view";

    public static readonly IReadOnlyList<string> All = [DronesView, DronesEdit, StockView, StockManage, UsersManage, DonorLinksManage, OrderListView];
}

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Mentor = "Mentor";
    public const string MentorViewer = "MentorViewer";

    public static readonly IReadOnlyList<string> All = [SuperAdmin, Mentor, MentorViewer];

    private static readonly Dictionary<string, string[]> PermissionsByRole = new(StringComparer.Ordinal)
    {
        [SuperAdmin] = [.. Permissions.All],
        [Mentor] = [Permissions.DronesView, Permissions.DronesEdit, Permissions.StockView, Permissions.DonorLinksManage],
        [MentorViewer] = [Permissions.DronesView, Permissions.StockView]
    };

    public static bool IsKnown(string? role) => role is not null && PermissionsByRole.ContainsKey(role);

    public static IReadOnlyList<string> PermissionsOf(string role) =>
        PermissionsByRole.TryGetValue(role, out var permissions) ? permissions : [];

    /// <summary>
    /// The role's permissions, plus the account's extra ones, minus the ones taken away. A super administrator always
    /// has everything: its permissions cannot be reduced, so the system can never lose its last way to manage accounts.
    /// </summary>
    public static IReadOnlyList<string> Effective(string role, IEnumerable<string> extra, IEnumerable<string> removed)
    {
        if (role == SuperAdmin)
        {
            return PermissionsOf(SuperAdmin);
        }

        return PermissionsOf(role)
            .Union(extra.Where(Permissions.All.Contains))
            .Except(removed)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
