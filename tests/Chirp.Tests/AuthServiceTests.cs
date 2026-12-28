using Chirp.Core;

namespace Chirp.Tests;

public sealed class AuthServiceTests
{
    private static AuthService CreateService() => new(new InMemoryChirpStore());

    [Fact]
    public void ValidateCredentials_DemoUser_Succeeds()
    {
        var service = CreateService();

        var user = service.ValidateCredentials("demo@xclone.io", "demo1234");

        Assert.NotNull(user);
        Assert.Equal("Sandeep Saurav", user!.Name);
        Assert.Equal("sandeepsaurav92", user.Handle);
    }

    [Theory]
    [InlineData("demo@xclone.io", "wrong-password")]
    [InlineData("nobody@xclone.io", "demo1234")]
    [InlineData("", "demo1234")]
    [InlineData("demo@xclone.io", "")]
    public void ValidateCredentials_Invalid_ReturnsNull(string email, string password)
    {
        var service = CreateService();

        Assert.Null(service.ValidateCredentials(email, password));
    }

    [Fact]
    public void Register_CreatesUserWhoCanLogIn()
    {
        var service = CreateService();

        var user = service.Register("New Person", "newperson", "new@example.com", "secret1");

        Assert.Equal("newperson", user.Handle);
        Assert.Equal(string.Empty, user.Bio);
        Assert.Equal(0, user.Followers);
        Assert.Equal(0, user.Following);
        Assert.False(string.IsNullOrWhiteSpace(user.AvatarColor));

        var loggedIn = service.ValidateCredentials("new@example.com", "secret1");
        Assert.NotNull(loggedIn);
        Assert.Equal(user.Id, loggedIn!.Id);
        Assert.Null(service.ValidateCredentials("new@example.com", "secret2"));
    }

    [Fact]
    public void Register_StoresPasswordAsPbkdf2HashNotPlaintext()
    {
        var service = CreateService();

        var user = service.Register("Hash Test", "hashtest", "hash@example.com", "secret1");

        Assert.NotEqual("secret1", user.PasswordHash);
        Assert.StartsWith("pbkdf2-sha256$", user.PasswordHash);
        Assert.True(PasswordHasher.Verify("secret1", user.PasswordHash));
        Assert.False(PasswordHasher.Verify("secret2", user.PasswordHash));
    }

    [Fact]
    public void PasswordHasher_SamePasswordProducesDifferentSalts()
    {
        var first = PasswordHasher.Hash("secret1");
        var second = PasswordHasher.Hash("secret1");

        Assert.NotEqual(first, second);
        Assert.True(PasswordHasher.Verify("secret1", first));
        Assert.True(PasswordHasher.Verify("secret1", second));
    }

    [Theory]
    [InlineData("", "validhandle", "a@example.com", "secret1")]        // empty name
    [InlineData("Name", "ab", "a@example.com", "secret1")]             // handle too short
    [InlineData("Name", "thishandleiswaytoolong", "a@example.com", "secret1")] // handle too long
    [InlineData("Name", "bad-handle", "a@example.com", "secret1")]     // invalid handle chars
    [InlineData("Name", "validhandle", "not-an-email", "secret1")]     // invalid email
    [InlineData("Name", "validhandle", "a@example.com", "short")]      // password too short
    public void Register_InvalidInput_ThrowsValidation(
        string name, string handle, string email, string password)
    {
        var service = CreateService();

        Assert.Throws<ChirpValidationException>(
            () => service.Register(name, handle, email, password));
    }

    [Fact]
    public void Register_DuplicateEmail_ThrowsConflict()
    {
        var service = CreateService();

        var ex = Assert.Throws<ChirpConflictException>(
            () => service.Register("Copy Cat", "copycat", "demo@xclone.io", "secret1"));

        Assert.Equal("Email already registered", ex.Message);
    }

    [Fact]
    public void Register_DuplicateHandle_ThrowsConflict()
    {
        var service = CreateService();

        var ex = Assert.Throws<ChirpConflictException>(
            () => service.Register("Copy Cat", "SandeepSaurav92", "copy@example.com", "secret1"));

        Assert.Equal("Username already taken", ex.Message);
    }

    [Fact]
    public void DeriveHandle_FromEmailPrefix()
    {
        var handle = HandleGenerator.DeriveHandle("john.doe+news@gmail.com", Array.Empty<string>());

        Assert.Equal("johndoenews", handle);
    }

    [Fact]
    public void DeriveHandle_UniqueifiesOnCollision()
    {
        var handle = HandleGenerator.DeriveHandle(
            "mayacodes@gmail.com", new[] { "mayacodes", "mayacodes1" });

        Assert.Equal("mayacodes2", handle);
    }

    [Fact]
    public void DeriveHandle_TruncatesTo15Characters()
    {
        var handle = HandleGenerator.DeriveHandle(
            "averyverylongemailprefix@gmail.com", Array.Empty<string>());

        Assert.Equal(15, handle.Length);
    }

    [Fact]
    public void GetOrCreateGoogleUser_CreatesThenFindsSameUser()
    {
        var service = CreateService();

        var created = service.GetOrCreateGoogleUser(
            "Grace Hopper", "grace.hopper@gmail.com", "https://example.com/grace.png");
        var found = service.GetOrCreateGoogleUser(
            "Grace Hopper", "grace.hopper@gmail.com", "https://example.com/grace2.png");

        Assert.Equal(created.Id, found.Id);
        Assert.Equal("gracehopper", created.Handle);
        Assert.Equal("https://example.com/grace2.png", found.AvatarUrl);
        // Google-only accounts cannot log in with a password.
        Assert.Null(service.ValidateCredentials("grace.hopper@gmail.com", "demo1234"));
    }

    [Fact]
    public void ResetPassword_ValidToken_ChangesPasswordAndInvalidatesToken()
    {
        var service = CreateService();
        service.Register("Reset User", "resetuser", "reset@example.com", "oldpass1");

        var token = service.CreatePasswordResetToken("reset@example.com");
        Assert.False(string.IsNullOrWhiteSpace(token));

        service.ResetPassword("reset@example.com", token, "newpass1");

        Assert.NotNull(service.ValidateCredentials("reset@example.com", "newpass1"));
        Assert.Null(service.ValidateCredentials("reset@example.com", "oldpass1"));

        // The same token cannot be used twice.
        Assert.Throws<ChirpValidationException>(
            () => service.ResetPassword("reset@example.com", token, "another1"));
    }

    [Fact]
    public void ResetPassword_ExpiredToken_ThrowsValidation()
    {
        var now = DateTimeOffset.UtcNow;
        var service = new AuthService(new InMemoryChirpStore(), () => now);
        service.Register("Expiry User", "expiryuser", "expiry@example.com", "oldpass1");

        var token = service.CreatePasswordResetToken("expiry@example.com");
        now = now.AddHours(1).AddMinutes(1);

        Assert.Throws<ChirpValidationException>(
            () => service.ResetPassword("expiry@example.com", token, "newpass1"));
        Assert.NotNull(service.ValidateCredentials("expiry@example.com", "oldpass1"));
    }

    [Fact]
    public void ResetPassword_WrongToken_ThrowsValidation()
    {
        var service = CreateService();
        service.Register("Wrong Token", "wrongtoken", "wrong@example.com", "oldpass1");
        service.CreatePasswordResetToken("wrong@example.com");

        Assert.Throws<ChirpValidationException>(
            () => service.ResetPassword("wrong@example.com", "not-the-token", "newpass1"));
    }

    [Fact]
    public void CreatePasswordResetToken_UnknownEmail_ReturnsNull()
    {
        var service = CreateService();

        Assert.Null(service.CreatePasswordResetToken("ghost@example.com"));
    }
}
