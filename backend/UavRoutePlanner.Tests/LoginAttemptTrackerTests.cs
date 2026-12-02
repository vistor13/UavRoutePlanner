using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using UavRoutePlanner.BLL.Models.Options;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class LoginAttemptTrackerTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly LoginAttemptTracker _tracker;

    public LoginAttemptTrackerTests()
    {
        var options = Options.Create(new AuthOptions { MaxFailedAttempts = 3, LockoutMinutes = 10 });
        _tracker = new LoginAttemptTracker(options, _time);
    }

    [Fact]
    public void IsLocked_NoFailures_ReturnsFalse()
    {
        Assert.False(_tracker.IsLocked("user"));
    }

    [Fact]
    public void IsLocked_BelowLimit_ReturnsFalse()
    {
        _tracker.RegisterFailure("user");
        _tracker.RegisterFailure("user");

        Assert.False(_tracker.IsLocked("user"));
    }

    [Fact]
    public void IsLocked_AtLimit_ReturnsTrue()
    {
        for (var i = 0; i < 3; i++) _tracker.RegisterFailure("user");

        Assert.True(_tracker.IsLocked("user"));
    }

    [Fact]
    public void IsLocked_DoesNotAffectOtherUsers()
    {
        for (var i = 0; i < 3; i++) _tracker.RegisterFailure("user");

        Assert.False(_tracker.IsLocked("other"));
    }

    [Fact]
    public void IsLocked_AfterLockoutExpires_ReturnsFalse()
    {
        for (var i = 0; i < 3; i++) _tracker.RegisterFailure("user");

        _time.Advance(TimeSpan.FromMinutes(11));

        Assert.False(_tracker.IsLocked("user"));
    }

    [Fact]
    public void Reset_UnlocksUser()
    {
        for (var i = 0; i < 3; i++) _tracker.RegisterFailure("user");

        _tracker.Reset("user");

        Assert.False(_tracker.IsLocked("user"));
    }
}
