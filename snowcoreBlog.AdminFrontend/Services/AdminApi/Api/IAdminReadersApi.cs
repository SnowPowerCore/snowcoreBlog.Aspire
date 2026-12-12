using Apizr.Configuring.Request;
using Refit;
using snowcoreBlog.PublicApi.BusinessObjects.Dto;
using snowcoreBlog.PublicApi.Utilities.Api;

namespace snowcoreBlog.AdminFrontend.Services.AdminApi.Api;

/// <summary>
/// Typed Refit contract for the ReadersManagement admin endpoints consumed by the
/// admin portal (server-side only).
/// </summary>
[Headers("Accept: application/json, application/problem+json")]
public interface IAdminReadersApi
{
    [Get("/admin/accounts/v1")]
    Task<IApiResponse<ApiResponse>> SearchAccounts([Query] int page, [Query] int pageSize, [Query] string? search, [RequestOptions] IApizrRequestOptions options);

    [Get("/admin/accounts/{id}/profile/v1")]
    Task<IApiResponse<ApiResponse>> GetProfile(Guid id, [RequestOptions] IApizrRequestOptions options);

    [Put("/admin/accounts/{id}/profile/v1")]
    Task<IApiResponse<ApiResponse>> UpdateProfile(Guid id, [Body] UpdateReaderProfileDto request, [RequestOptions] IApizrRequestOptions options);

    [Delete("/admin/accounts/{id}/v1")]
    Task<IApiResponse<ApiResponse>> DeleteAccount(Guid id, [RequestOptions] IApizrRequestOptions options);
}