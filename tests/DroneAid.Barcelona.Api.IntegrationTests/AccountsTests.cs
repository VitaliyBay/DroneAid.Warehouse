using System.Net;
using System.Net.Http.Json;
using DroneAid.Barcelona.Api.Data;
using DroneAid.Barcelona.Api.Models;
using DroneAid.Barcelona.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DroneAid.Barcelona.Api.IntegrationTests;

public sealed class AccountsTests
{
    private static object Update(string role, bool active = true, string[]? extra = null, string[]? removed = null) =>
        new { role, isActive = active, extraPermissions = extra ?? [], removedPermissions = removed ?? [] };

    private static async Task<(Guid Id, string Password)> CreateAccountAsync(HttpClient admin, string userName, string role)
    {
        var response = await admin.PostAsJsonAsync("/api/users", new { userName, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        return (body.GetProperty("user").GetProperty("id").GetGuid(), body.GetProperty("temporaryPassword").GetString()!);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string userName, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { userName, password });

    [Fact]
    public async Task A_new_account_gets_a_temporary_password_that_is_shown_once_and_must_be_replaced()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();

        var (id, temporary) = await CreateAccountAsync(admin, "new.mentor", Roles.Mentor);

        Assert.Equal(16, temporary.Length);
        var list = await (await admin.GetAsync("/api/users")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(temporary, list, StringComparison.Ordinal); // never readable again
        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().Users.SingleAsync(user => user.Id == id);
        Assert.DoesNotContain(temporary, stored.PasswordHash, StringComparison.Ordinal);
        Assert.True(stored.MustChangePassword);

        var person = factory.CreateAnonymousClient();
        var login = await LoginAsync(person, "NEW.MENTOR", temporary);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True((await login.ReadJsonAsync()).GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task Until_the_temporary_password_is_replaced_nothing_but_changing_it_works()
    {
        using var factory = new ApiFactory();
        var (_, temporary) = await CreateAccountAsync(factory.CreateClient(), "newcomer", Roles.Mentor);
        var person = factory.CreateAnonymousClient();
        await LoginAsync(person, "newcomer", temporary);

        var blocked = await person.GetAsync("/api/drones");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("auth.passwordChangeRequired", (await blocked.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/auth/me")).StatusCode);

        var change = await person.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword = "my-own-long-password" });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/drones")).StatusCode); // same session, now free
        Assert.False((await (await person.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(factory.CreateAnonymousClient(), "newcomer", temporary)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(factory.CreateAnonymousClient(), "newcomer", "my-own-long-password")).StatusCode);
    }

    [Theory]
    [InlineData("wrong-current-password", "another-long-password", "auth.currentPasswordWrong")]
    [InlineData("a-long-test-password", "short", "auth.passwordTooShort")]
    [InlineData("a-long-test-password", "a-long-test-password", "auth.passwordUnchanged")]
    public async Task Changing_a_password_checks_the_current_one_the_length_and_that_it_is_new(string current, string next, string code)
    {
        using var factory = new ApiFactory();
        await TestAuth.CreateUserAsync(factory.Services, "changer", Roles.Mentor);
        var person = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "changer"));

        var response = await person.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = current, newPassword = next });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Changing_the_password_ends_the_other_sessions_of_the_account_but_not_this_one()
    {
        using var factory = new ApiFactory();
        await TestAuth.CreateUserAsync(factory.Services, "twice", Roles.Mentor);
        var here = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "twice"));
        var elsewhere = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "twice"));

        await here.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = "a-long-test-password", newPassword = "a-brand-new-password" });

        Assert.Equal(HttpStatusCode.OK, (await here.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await elsewhere.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("ab", Roles.Mentor, HttpStatusCode.BadRequest, "request.invalid")]
    [InlineData("has space", Roles.Mentor, HttpStatusCode.BadRequest, "user.userNameInvalid")]
    [InlineData("fine.name", "King", HttpStatusCode.BadRequest, "user.roleInvalid")]
    [InlineData("TEST-ADMIN", Roles.Mentor, HttpStatusCode.Conflict, "user.exists")]
    public async Task Creating_an_account_refuses_bad_names_unknown_roles_and_duplicates(string name, string role, HttpStatusCode status, string code)
    {
        using var factory = new ApiFactory();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/users", new { userName = name, role });

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Deactivating_an_account_ends_its_sessions_and_the_person_can_sign_in_again_once_it_is_activated()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var id = await TestAuth.CreateUserAsync(factory.Services, "sleeper", Roles.Mentor);
        var person = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "sleeper"));
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/drones")).StatusCode);

        await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor, active: false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync("/api/drones")).StatusCode);

        await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor));
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync("/api/drones")).StatusCode); // the old session is gone
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(factory.CreateAnonymousClient(), "sleeper", "a-long-test-password")).StatusCode);
    }

    [Fact]
    public async Task Nobody_can_deactivate_or_demote_their_own_account()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var me = (await (await admin.GetAsync("/api/users")).ReadJsonAsync()).EnumerateArray()
            .Single(user => user.GetProperty("userName").GetString() == TestAuth.AdminUserName).GetProperty("id").GetGuid();

        var demote = await admin.PutAsJsonAsync($"/api/users/{me}", Update(Roles.Mentor));
        var deactivate = await admin.PutAsJsonAsync($"/api/users/{me}", Update(Roles.SuperAdmin, active: false));

        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal("user.selfLockout", (await demote.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);
    }

    [Fact]
    public async Task A_super_administrator_may_demote_another_one_and_one_always_remains()
    {
        using var factory = new ApiFactory();
        var firstId = await AdminIdAsync(factory);
        await TestAuth.CreateUserAsync(factory.Services, "second-boss", Roles.SuperAdmin);
        var second = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "second-boss"));

        Assert.Equal(HttpStatusCode.OK, (await second.PutAsJsonAsync($"/api/users/{firstId}", Update(Roles.Mentor))).StatusCode);

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<DroneAidDbContext>();
        Assert.Equal(1, await database.Users.CountAsync(user => user.Role == Roles.SuperAdmin && user.IsActive));
    }

    [Fact]
    public async Task Extra_and_removed_permissions_are_saved_cleaned_and_shown_as_the_effective_set()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var id = await TestAuth.CreateUserAsync(factory.Services, "tuned", Roles.MentorViewer);

        var response = await admin.PutAsJsonAsync($"/api/users/{id}", Update(
            Roles.MentorViewer,
            extra: [Permissions.DronesEdit, Permissions.DronesView], // drones.view is already in the role
            removed: [Permissions.StockView, Permissions.StockManage])); // stock.manage was never there

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal([Permissions.DronesEdit], body.GetProperty("extraPermissions").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal([Permissions.StockView], body.GetProperty("removedPermissions").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(
            [Permissions.DronesEdit, Permissions.DronesView],
            body.GetProperty("permissions").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact]
    public async Task An_unknown_permission_or_role_is_refused()
    {
        using var factory = new ApiFactory();
        var id = await TestAuth.CreateUserAsync(factory.Services, "picky", Roles.Mentor);
        var admin = factory.CreateClient();

        var permission = await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor, extra: ["everything.do"]));
        var role = await admin.PutAsJsonAsync($"/api/users/{id}", Update("Emperor"));

        Assert.Equal("user.permissionInvalid", (await permission.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal("user.roleInvalid", (await role.ReadJsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/users/{Guid.NewGuid()}", Update(Roles.Mentor))).StatusCode);
    }

    [Fact]
    public async Task Resetting_a_password_signs_the_person_out_everywhere_unlocks_the_account_and_demands_a_new_password()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var id = await TestAuth.CreateUserAsync(factory.Services, "forgetful", Roles.Mentor);
        var open = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "forgetful"));
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(factory.CreateAnonymousClient(), "forgetful", "wrong-password");
        }

        var reset = await admin.PostAsync($"/api/users/{id}/reset-password", null);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var temporary = (await reset.ReadJsonAsync()).GetProperty("temporaryPassword").GetString()!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await open.GetAsync("/api/auth/me")).StatusCode);
        var login = await LoginAsync(factory.CreateAnonymousClient(), "forgetful", temporary); // was locked, is not any more
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True((await login.ReadJsonAsync()).GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(factory.CreateAnonymousClient(), "forgetful", "a-long-test-password")).StatusCode);
    }

    [Fact]
    public async Task Nobody_resets_their_own_password_that_way()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var me = (await (await admin.GetAsync("/api/users")).ReadJsonAsync()).EnumerateArray()
            .Single(user => user.GetProperty("userName").GetString() == TestAuth.AdminUserName).GetProperty("id").GetGuid();

        var response = await admin.PostAsync($"/api/users/{me}/reset-password", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("user.selfReset", (await response.ReadJsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Account_changes_are_audited_with_who_did_them_and_never_contain_a_password()
    {
        using var factory = new ApiFactory();
        var admin = factory.CreateClient();
        var (id, temporary) = await CreateAccountAsync(admin, "audited", Roles.MentorViewer);
        await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor, extra: [Permissions.StockManage]));
        await admin.PostAsync($"/api/users/{id}/reset-password", null);

        using var scope = factory.Services.CreateScope();
        var events = await scope.ServiceProvider.GetRequiredService<DroneAidDbContext>().AuthAuditEvents
            .Where(item => item.UserId == id).OrderBy(item => item.AtUtc).ToListAsync();

        Assert.Equal(
            new[] { AuthAuditEventTypes.PasswordReset, AuthAuditEventTypes.UserCreated, AuthAuditEventTypes.UserUpdated },
            events.Select(item => item.Type).Order().ToArray());
        Assert.All(events, item => Assert.NotNull(item.ActorUserId));
        Assert.Contains("role MentorViewer to Mentor", events.Single(item => item.Type == AuthAuditEventTypes.UserUpdated).Detail, StringComparison.Ordinal);
        Assert.All(events, item => Assert.DoesNotContain(temporary, item.Detail ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_roles_endpoint_lists_the_roles_with_their_permissions()
    {
        using var factory = new ApiFactory();

        var roles = await (await factory.CreateClient().GetAsync("/api/users/roles")).ReadJsonAsync();

        var names = roles.EnumerateArray().Select(role => role.GetProperty("role").GetString()).ToList();
        Assert.Equal([Roles.SuperAdmin, Roles.Mentor, Roles.MentorViewer], names);
    }

    private static async Task<HttpClient> DelegateAsync(ApiFactory factory)
    {
        await TestAuth.CreateUserAsync(factory.Services, "delegate", Roles.Mentor, extraPermissions: [Permissions.UsersManage]);
        return factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "delegate"));
    }

    private static async Task<Guid> AdminIdAsync(ApiFactory factory) =>
        (await (await factory.CreateClient().GetAsync("/api/users")).ReadJsonAsync()).EnumerateArray()
            .Single(user => user.GetProperty("userName").GetString() == TestAuth.AdminUserName).GetProperty("id").GetGuid();

    [Fact]
    public async Task A_delegate_with_users_manage_cannot_create_promote_edit_or_reset_a_super_administrator()
    {
        using var factory = new ApiFactory();
        var helper = await DelegateAsync(factory);
        var delegateId = (await (await helper.GetAsync("/api/users")).ReadJsonAsync()).EnumerateArray()
            .Single(user => user.GetProperty("userName").GetString() == "delegate").GetProperty("id").GetGuid();
        var adminId = await AdminIdAsync(factory);

        var responses = new[]
        {
            await helper.PostAsJsonAsync("/api/users", new { userName = "sneaky", role = Roles.SuperAdmin }),
            await helper.PutAsJsonAsync($"/api/users/{delegateId}", Update(Roles.SuperAdmin)),
            await helper.PutAsJsonAsync($"/api/users/{adminId}", Update(Roles.Mentor)),
            await helper.PutAsJsonAsync($"/api/users/{adminId}", Update(Roles.SuperAdmin, active: false)),
            await helper.PostAsync($"/api/users/{adminId}/reset-password", null)
        };

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
        Assert.All(responses, response => Assert.Equal("user.superAdminOnly", response.ReadJsonAsync().GetAwaiter().GetResult().GetProperty("code").GetString()));
    }

    [Fact]
    public async Task A_delegate_cannot_hand_out_permissions_it_does_not_have_nor_users_manage_and_cannot_lock_itself_out()
    {
        using var factory = new ApiFactory();
        var helper = await DelegateAsync(factory);
        var other = await TestAuth.CreateUserAsync(factory.Services, "other", Roles.MentorViewer);
        var self = (await (await helper.GetAsync("/api/users")).ReadJsonAsync()).EnumerateArray()
            .Single(user => user.GetProperty("userName").GetString() == "delegate").GetProperty("id").GetGuid();

        var stock = await helper.PutAsJsonAsync($"/api/users/{other}", Update(Roles.MentorViewer, extra: [Permissions.StockManage]));
        var users = await helper.PutAsJsonAsync($"/api/users/{other}", Update(Roles.MentorViewer, extra: [Permissions.UsersManage]));
        var deactivate = await helper.PutAsJsonAsync($"/api/users/{self}", Update(Roles.Mentor, active: false, extra: [Permissions.UsersManage]));

        Assert.Equal(HttpStatusCode.Forbidden, stock.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deactivate.StatusCode); // it also tries to grant users.manage
        var plain = await helper.PutAsJsonAsync($"/api/users/{self}", Update(Roles.Mentor, active: false));
        Assert.Equal(HttpStatusCode.Conflict, plain.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await helper.PostAsJsonAsync("/api/users", new { userName = "fine", role = Roles.Mentor })).StatusCode);
    }

    [Fact]
    public async Task Two_super_administrators_demoting_each_other_at_once_never_leave_none()
    {
        for (var round = 0; round < 8; round++)
        {
            using var factory = new ApiFactory();
            var first = await AdminIdAsync(factory);
            var secondId = await TestAuth.CreateUserAsync(factory.Services, "second-boss", Roles.SuperAdmin);
            var second = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "second-boss"));

            await Task.WhenAll(
                factory.CreateClient().PutAsJsonAsync($"/api/users/{secondId}", Update(Roles.Mentor)),
                second.PutAsJsonAsync($"/api/users/{first}", Update(Roles.Mentor)));

            using var scope = factory.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<DroneAidDbContext>();
            Assert.True(await database.Users.CountAsync(user => user.Role == Roles.SuperAdmin && user.IsActive) >= 1);
        }
    }

    [Fact]
    public async Task Deactivating_an_account_removes_its_sessions_so_activating_it_again_does_not_revive_them()
    {
        using var factory = new ApiFactory();
        var id = await TestAuth.CreateUserAsync(factory.Services, "revive", Roles.Mentor);
        var person = factory.CreateAnonymousClient().WithSession(await TestAuth.StartSessionAsync(factory.Services, "revive"));
        var admin = factory.CreateClient();

        await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor, active: false));
        await admin.PutAsJsonAsync($"/api/users/{id}", Update(Roles.Mentor));

        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync("/api/auth/me")).StatusCode);
    }
}
