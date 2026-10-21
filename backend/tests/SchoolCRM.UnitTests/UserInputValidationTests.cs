using SchoolCRM.Application.Users;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class UserInputValidationTests
{
    [Theory]
    [InlineData("Teacher", true)]
    [InlineData("Manager", true)]
    [InlineData("Teacher,Manager", true)]
    [InlineData("Admin", false)]
    [InlineData("Teacher,Admin", false)]
    [InlineData("Teacher,Teacher", false)]
    [InlineData("Student", false)]
    [InlineData("", false)]
    public void OnlyDistinctTeacherAndManagerRolesCanBeAssigned(string roles, bool allowed)
    {
        var request = new UpdateUserRolesRequest(roles.Split(',', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(allowed, request.Validate().Count == 0);
    }

    [Fact]
    public void MissingRolesAndInvalidProfileAreRejectedBeforeIdentityPersistence()
    {
        Assert.NotEmpty(new UpdateUserRolesRequest(null).Validate());
        var missing = new CreateUserRequest(null, null, null).Validate();
        Assert.Equal(new[] { "DisplayName", "Roles", "UserName" }, missing.Keys.Order().ToArray());
        Assert.NotEmpty(new UpdateUserRequest("has space", "Сотрудник").Validate());
        Assert.NotEmpty(new UpdateUserRequest("fictional", "\n").Validate());
        Assert.NotEmpty(new UpdateUserRequest("fictional", new string('x', 201)).Validate());
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1_000_000, 100, true)]
    [InlineData(0, 20, false)]
    [InlineData(1, 101, false)]
    [InlineData(int.MaxValue, int.MaxValue, false)]
    public void PaginationIsBoundedWithoutOverflow(int page, int pageSize, bool allowed)
        => Assert.Equal(allowed, new UserListQuery(page, pageSize).Validate().Count == 0);
}
