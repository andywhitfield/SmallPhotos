using System.Security.Claims;
using MediatR;

namespace SmallPhotos.Web.Handlers.Models;

public class ReminiscePageRequest(ClaimsPrincipal user, string from) : IRequest<ReminiscePageResponse>
{
    public const string FromAll = "all";
    public const string FromYear = "year";

    public ClaimsPrincipal User { get; } = user;
    public string From { get; } = from;
}