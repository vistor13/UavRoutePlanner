using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class PasswordHasherTests
{
    private readonly BCryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_DoesNotContainPlainPassword()
    {
        var hash = _hasher.Hash("Secret123");

        Assert.DoesNotContain("Secret123", hash);
    }

    [Fact]
    public void Hash_SamePasswordGivesDifferentHashes()
    {
        Assert.NotEqual(_hasher.Hash("Secret123"), _hasher.Hash("Secret123"));
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("Secret123");

        Assert.True(_hasher.Verify("Secret123", hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = _hasher.Hash("Secret123");

        Assert.False(_hasher.Verify("secret123", hash));
    }
}
