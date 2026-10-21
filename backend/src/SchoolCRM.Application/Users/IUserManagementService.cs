namespace SchoolCRM.Application.Users;

public enum UserOperationError { Validation, NotFound, Forbidden, Conflict, Unauthorized }

public sealed record UserOperationResult<T>(T? Value, UserOperationError? Error = null,
    Dictionary<string, string[]>? Errors = null)
{
    public static UserOperationResult<T> Success(T value) => new(value);
    public static UserOperationResult<T> Failure(UserOperationError error, Dictionary<string, string[]>? errors = null)
        => new(default, error, errors);
}

public interface IUserManagementService
{
    Task<UserPage> ListAsync(UserListQuery query, CancellationToken token);
    Task<UserResponse?> GetAsync(Guid id, CancellationToken token);
    Task<UserOperationResult<TemporaryPasswordResponse>> CreateAsync(CreateUserRequest request, CancellationToken token);
    Task<UserOperationResult<UserResponse>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken token);
    Task<UserOperationResult<UserResponse>> SetRolesAsync(Guid id, UpdateUserRolesRequest request, CancellationToken token);
    Task<UserOperationResult<UserResponse>> SetActiveAsync(Guid id, bool active, CancellationToken token);
    Task<UserOperationResult<TemporaryPasswordResponse>> ResetPasswordAsync(Guid id, CancellationToken token);
    Task<UserOperationResult<bool>> ChangeRequiredPasswordAsync(Guid id, string securityStamp,
        ChangePasswordRequest request, CancellationToken token);
}
