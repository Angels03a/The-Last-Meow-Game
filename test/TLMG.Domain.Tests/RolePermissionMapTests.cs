using Xunit;

using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;

public class RolePermissionMapTests
{
    [Theory]
    [InlineData(SystemPermission.UseChat)]
    [InlineData(SystemPermission.CreateRoom)]
    [InlineData(SystemPermission.SendFriendRequest)]
    [InlineData(SystemPermission.ManageProfile)]
    [InlineData(SystemPermission.ChangePassword)]
    public void IsGranted_GuestWithRestrictedPermission_ReturnsFalse(SystemPermission restrictedPermission)
    {
        AccountRole guestRole = AccountRole.Guest;

        bool isGranted = RolePermissionMap.IsGranted(guestRole, restrictedPermission);

        Assert.False(isGranted);
    }

    [Theory]
    [InlineData(SystemPermission.RespondToFriendRequest)]
    [InlineData(SystemPermission.AcceptRoomInvitation)]
    [InlineData(SystemPermission.InviteFriendToRoom)]
    public void IsGranted_GuestWithAllowedPermission_ReturnsTrue(SystemPermission allowedPermission)
    {
        AccountRole guestRole = AccountRole.Guest;

        bool isGranted = RolePermissionMap.IsGranted(guestRole, allowedPermission);

        Assert.True(isGranted);
    }

    [Theory]
    [InlineData(SystemPermission.UseChat)]
    [InlineData(SystemPermission.CreateRoom)]
    [InlineData(SystemPermission.SendFriendRequest)]
    [InlineData(SystemPermission.RespondToFriendRequest)]
    [InlineData(SystemPermission.AcceptRoomInvitation)]
    [InlineData(SystemPermission.InviteFriendToRoom)]
    [InlineData(SystemPermission.ManageProfile)]
    [InlineData(SystemPermission.ChangePassword)]
    public void IsGranted_RegisteredPlayerWithAnyPermission_ReturnsTrue(SystemPermission permission)
    {
        AccountRole registeredRole = AccountRole.RegisteredPlayer;

        bool isGranted = RolePermissionMap.IsGranted(registeredRole, permission);

        Assert.True(isGranted);
    }
}

public class GuestIdentityTests
{
    [Fact]
    public void CreateNickname_WithMaximumGuestNumber_FitsNicknameMaximumLength()
    {
        int maximumGuestNumber = GuestIdentity.MaximumGuestNumber;

        string nickname = GuestIdentity.CreateNickname(maximumGuestNumber);

        Assert.True(nickname.Length <= ValidationRules.NicknameMaximumLength);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void IsGuestUserId_VariousIds_ClassifiesByIdSign(int userId, bool isGuestExpected)
    {
        int candidateUserId = userId;

        bool isGuest = GuestIdentity.IsGuestUserId(candidateUserId);

        Assert.Equal(isGuestExpected, isGuest);
    }
}