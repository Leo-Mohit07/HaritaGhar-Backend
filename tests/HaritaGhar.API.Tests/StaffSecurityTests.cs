using System.Net;
using System.Text.Json.Nodes;

namespace HaritaGhar.API.Tests;

public sealed class StaffSecurityTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string NewPassword = "my own long password";

    private void RequireDocker() => Assert.SkipWhen(fixture.SkipReason is not null, fixture.SkipReason ?? string.Empty);

    private async Task<Guid> RoleIdAsync(string name)
    {
        var roles = (await fixture.Owner.GetAsync("admin/roles")).ShouldSucceed();
        return roles.Body!["roles"]!.AsArray().Single(role => role!["name"]!.GetValue<string>() == name)!["id"]!.GetValue<Guid>();
    }

    private async Task<Guid> CreateRoleAsync(params string[] permissions) =>
        (await fixture.Owner.PostAsync("admin/roles", new { name = $"Role {Guid.NewGuid():N}"[..20], permissions })).ShouldSucceed().Get<Guid>("id");

    // Goes through everything a new colleague does, from the temporary password to the first sign-in.
    private async Task<(ApiSession Session, string Email, MfaSetup Mfa)> JoinAsync(Guid roleId)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var added = (await fixture.Owner.PostAsync("admin/staff", new { name = "New Colleague", email, roleId })).ShouldSucceed();
        var session = fixture.NewSession();
        (await session.PostAsync("auth/admin/password", new { email, currentPassword = added.Get<string>("temporaryPassword"), newPassword = NewPassword }))
            .ShouldSucceed();
        var mfa = await session.SetUpMfaAsync(email, NewPassword);
        await session.SignInStaffAsync(email, NewPassword, Totp.Now(mfa.Secret));
        return (session, email, mfa);
    }

    [Fact]
    public async Task New_colleague_must_replace_the_password_and_set_up_a_phone_first()
    {
        RequireDocker();
        const string email = "asha@example.com";
        var added = (await fixture.Owner.PostAsync("admin/staff", new { name = "Asha", email, roleId = await RoleIdAsync("Support") })).ShouldSucceed();
        var temporary = added.Get<string>("temporaryPassword");
        var session = fixture.NewSession();

        (await session.TrySignInStaffAsync(email, temporary, null)).ShouldFail(HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");
        (await session.PostAsync("auth/admin/mfa/setup", new { email, password = temporary }))
            .ShouldFail(HttpStatusCode.Forbidden, "Auth.PasswordChangeRequired");
        (await session.PostAsync("auth/admin/password", new { email, currentPassword = temporary, newPassword = temporary }))
            .ShouldFail(HttpStatusCode.BadRequest, "Auth.SamePassword");
        (await session.PostAsync("auth/admin/password", new { email, currentPassword = temporary, newPassword = NewPassword })).ShouldSucceed();
        (await session.TrySignInStaffAsync(email, NewPassword, null)).ShouldFail(HttpStatusCode.Forbidden, "Auth.MfaSetupRequired");

        var mfa = await session.SetUpMfaAsync(email, NewPassword);
        await session.SignInStaffAsync(email, NewPassword, Totp.Now(mfa.Secret));

        // Support looks people up and nothing else.
        (await session.GetAsync("admin/users")).ShouldSucceed();
        (await session.GetAsync("admin/partners")).ShouldSucceed();
        foreach (var path in new[] { "admin/staff", "admin/roles", "admin/audit-log", "admin/refunds", "admin/tax-rules", "admin/kyc-requirements" })
        {
            (await session.GetAsync(path)).Status.ShouldBe(HttpStatusCode.Forbidden, path);
        }

        var me = (await session.GetAsync("auth/me")).ShouldSucceed();
        me.Body!["permissions"]!.AsArray().Select(code => code!.GetValue<string>()).ShouldBe(["partners.read", "users.read"]);
    }

    [Fact]
    public async Task Code_works_once_and_so_does_each_recovery_code()
    {
        RequireDocker();
        var (session, email, mfa) = await JoinAsync(await RoleIdAsync("Finance"));

        (await session.TrySignInStaffAsync(email, NewPassword, null)).ShouldFail(HttpStatusCode.Unauthorized, "Auth.MfaCodeRequired");
        (await session.PostAsync("auth/admin/mfa/setup", new { email, password = NewPassword })).ShouldFail(HttpStatusCode.Conflict, "Auth.MfaAlreadyEnabled");

        var code = Totp.Now(mfa.Secret, stepsAhead: 1);
        (await session.TrySignInStaffAsync(email, NewPassword, code)).ShouldSucceed();
        (await session.TrySignInStaffAsync(email, NewPassword, code)).ShouldFail(HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");

        var recoveryCode = $"{mfa.RecoveryCodes[0][..5]}-{mfa.RecoveryCodes[0][5..]}".ToLowerInvariant();
        (await session.TrySignInStaffAsync(email, NewPassword, recoveryCode)).ShouldSucceed();
        (await session.TrySignInStaffAsync(email, NewPassword, recoveryCode)).ShouldFail(HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_without_saying_so()
    {
        RequireDocker();
        var (_, email, mfa) = await JoinAsync(await RoleIdAsync("Finance"));
        var attacker = fixture.NewSession();

        // Sent together on purpose: each one has to be counted.
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => attacker.TrySignInStaffAsync(email, "wrong password", null)));

        var locked = await fixture.NewSession().TrySignInStaffAsync(email, NewPassword, Totp.Now(mfa.Secret, 1));
        var unknown = await fixture.NewSession().TrySignInStaffAsync("nobody@example.com", NewPassword, null);
        locked.ShouldFail(HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
        locked.Body!["detail"]!.GetValue<string>().ShouldBe(unknown.Body!["detail"]!.GetValue<string>());

        await fixture.SqlAsync($"UPDATE identity.users SET locked_until_utc = now() - interval '1 second' WHERE email = '{email}'");
        (await fixture.NewSession().TrySignInStaffAsync(email, "wrong password", null)).ShouldFail(HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
        (await fixture.NewSession().TrySignInStaffAsync(email, NewPassword, Totp.Now(mfa.Secret, 1))).ShouldSucceed();
    }

    [Fact]
    public async Task Staff_cannot_give_themselves_or_others_more_than_they_have()
    {
        RequireDocker();
        var managerRole = await CreateRoleAsync("staff.manage", "roles.manage", "users.read", "users.suspend");
        var (manager, _, _) = await JoinAsync(managerRole);
        var (admin, _, _) = await JoinAsync(await RoleIdAsync("Admin"));
        var supportRole = await CreateRoleAsync("users.read");
        const string beyond = "Role.BeyondOwnAuthority";

        // Creating or promoting an account that is stronger than their own.
        (await manager.PostAsync("admin/staff", new { name = "X", email = "x1@example.com", isSuperAdmin = true })).ShouldFail(HttpStatusCode.Forbidden, beyond);
        (await manager.PostAsync("admin/staff", new { name = "X", email = "x2@example.com", roleId = await RoleIdAsync("Admin") }))
            .ShouldFail(HttpStatusCode.Forbidden, beyond);
        (await manager.PutAsync($"admin/staff/{manager.UserId}/role", new { roleId = supportRole })).ShouldFail(HttpStatusCode.Conflict, "Auth.CannotManageSelf");

        // Widening a role, their own or a new one.
        (await manager.PostAsync($"admin/roles/{managerRole}/permissions", new { permission = "users.read" }))
            .ShouldFail(HttpStatusCode.Forbidden, "Role.CannotChangeOwnRole");
        (await manager.PostAsync($"admin/roles/{supportRole}/permissions", new { permission = "audit.read" })).ShouldFail(HttpStatusCode.Forbidden, beyond);
        (await manager.PostAsync("admin/roles", new { name = "Sneaky", permissions = new[] { "partners.kyc" } })).ShouldFail(HttpStatusCode.Forbidden, beyond);

        // Taking over or locking out someone stronger, through either set of endpoints.
        foreach (var target in new[] { fixture.Owner.UserId, admin.UserId })
        {
            (await manager.PostAsync($"admin/staff/{target}/reset-password")).ShouldFail(HttpStatusCode.Forbidden, beyond);
            (await manager.PostAsync($"admin/staff/{target}/reset-mfa")).ShouldFail(HttpStatusCode.Forbidden, beyond);
            (await manager.PostAsync($"admin/users/{target}/suspend", new { reason = "x" })).ShouldFail(HttpStatusCode.Forbidden, beyond);
        }

        // An ordinary admin may suspend customers but no colleague at all.
        (await admin.PostAsync($"admin/users/{manager.UserId}/suspend", new { reason = "x" })).ShouldFail(HttpStatusCode.Forbidden, beyond);
        (await fixture.Owner.PostAsync($"admin/staff/{fixture.Owner.UserId}/suspend", new { reason = "x" })).ShouldFail(HttpStatusCode.Conflict, "Auth.CannotManageSelf");

        // What they are allowed to do still works.
        (await manager.PostAsync("admin/staff", new { name = "Y", email = "y@example.com", roleId = supportRole })).ShouldSucceed();
    }

    [Fact]
    public async Task Losing_a_permission_or_the_account_counts_on_the_next_request()
    {
        RequireDocker();
        var role = await CreateRoleAsync("users.read", "tax.manage");
        var (staff, _, _) = await JoinAsync(role);
        (await staff.GetAsync("admin/tax-rules")).ShouldSucceed();

        (await fixture.Owner.SendAsync(HttpMethod.Delete, $"admin/roles/{role}/permissions/tax.manage")).ShouldSucceed();
        (await staff.GetAsync("admin/tax-rules")).Status.ShouldBe(HttpStatusCode.Forbidden);
        (await staff.GetAsync("admin/users")).ShouldSucceed();

        (await fixture.Owner.PostAsync($"admin/staff/{staff.UserId}/suspend", new { reason = "Left the company" })).ShouldSucceed();
        (await staff.GetAsync("admin/users")).Status.ShouldBe(HttpStatusCode.Forbidden);

        (await fixture.Owner.SendAsync(HttpMethod.Delete, $"admin/roles/{role}")).ShouldFail(HttpStatusCode.Conflict, "Role.InUse");
    }

    [Fact]
    public async Task Every_change_is_logged_without_secrets_and_the_log_cannot_be_edited()
    {
        RequireDocker();
        var role = await CreateRoleAsync("users.read");
        var (staff, _, _) = await JoinAsync(role);
        (await fixture.Owner.PostAsync($"admin/staff/{staff.UserId}/reset-password")).ShouldSucceed();
        (await fixture.Owner.PutAsync($"admin/staff/{staff.UserId}/role", new { roleId = Guid.NewGuid() })).ShouldFail(HttpStatusCode.NotFound, "Role.NotFound");

        var log = (await fixture.Owner.GetAsync($"admin/audit-log?subjectId={staff.UserId}")).ShouldSucceed();
        var actions = log.Body!["items"]!.AsArray().Select(entry => entry!["action"]!.GetValue<string>()).ToArray();
        actions.ShouldBe(["ResetStaffPassword", "SignIn", "SetUpAuthenticator", "ChangeOwnPassword"]);

        JsonNode reset = log.Body!["items"]![0]!;
        reset["actorEmail"]!.GetValue<string>().ShouldBe(ApiFixture.OwnerEmail);
        reset["ipAddress"]!.GetValue<string>().ShouldStartWith("192.0.");
        log.Body.ToJsonString().ShouldNotContain(NewPassword);

        foreach (var sql in new[] { "UPDATE audit.entries SET action = 'x'", "DELETE FROM audit.entries", "TRUNCATE audit.entries" })
        {
            (await Should.ThrowAsync<Npgsql.PostgresException>(() => fixture.SqlAsync(sql))).MessageText.ShouldBe("The audit log cannot be changed.");
        }
    }
}
