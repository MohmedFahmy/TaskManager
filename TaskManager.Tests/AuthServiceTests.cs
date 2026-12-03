using TaskManager.Api.DTOs;
using TaskManager.Api.Exceptions;

namespace TaskManager.Tests;

public class AuthServiceTests
{
    private static readonly RegisterRequest Reg = new("Mo@Example.com", "Mo", "Passw0rdOK");

    [Fact]
    public async Task Register_Then_Login_Works_And_Email_Is_Normalized()
    {
        var auth = TestHelpers.NewAuth(TestHelpers.NewDb());
        await auth.RegisterAsync(Reg);
        var res = await auth.LoginAsync(new LoginRequest("mo@example.com", "Passw0rdOK"));
        Assert.False(string.IsNullOrEmpty(res.AccessToken));
        Assert.False(string.IsNullOrEmpty(res.RefreshToken));
    }

    [Fact]
    public async Task Register_Duplicate_Email_Throws_Conflict()
    {
        var auth = TestHelpers.NewAuth(TestHelpers.NewDb());
        await auth.RegisterAsync(Reg);
        await Assert.ThrowsAsync<ConflictException>(() => auth.RegisterAsync(Reg));
    }

    [Fact]
    public async Task Login_With_Wrong_Password_Throws_Unauthorized()
    {
        var auth = TestHelpers.NewAuth(TestHelpers.NewDb());
        await auth.RegisterAsync(Reg);
        await Assert.ThrowsAsync<UnauthorizedAppException>(
            () => auth.LoginAsync(new LoginRequest("mo@example.com", "wrong")));
    }

    [Fact]
    public async Task Password_Is_Stored_Hashed()
    {
        var db = TestHelpers.NewDb();
        await TestHelpers.NewAuth(db).RegisterAsync(Reg);
        Assert.NotEqual("Passw0rdOK", db.Users.Single().PasswordHash);
    }

    [Fact]
    public async Task Refresh_Rotates_Token_And_Old_One_Stops_Working()
    {
        var auth = TestHelpers.NewAuth(TestHelpers.NewDb());
        var first = await auth.RegisterAsync(Reg);
        var second = await auth.RefreshAsync(first.RefreshToken);

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => auth.RefreshAsync(first.RefreshToken));
    }

    [Fact]
    public async Task Logout_Revokes_Refresh_Token()
    {
        var auth = TestHelpers.NewAuth(TestHelpers.NewDb());
        var res = await auth.RegisterAsync(Reg);
        await auth.LogoutAsync(res.RefreshToken);
        await Assert.ThrowsAsync<UnauthorizedAppException>(() => auth.RefreshAsync(res.RefreshToken));
    }
}
