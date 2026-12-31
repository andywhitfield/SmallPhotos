using MediatR;
using Microsoft.EntityFrameworkCore;
using SmallPhotos.Data;
using SmallPhotos.Model;
using SmallPhotos.Web.Handlers.Models;
using SmallPhotos.Web.Model;

namespace SmallPhotos.Web.Handlers;

public class ReminiscePageRequestHandler(
    ILogger<ReminiscePageRequestHandler> logger,
    TimeProvider timeProvider,
    IUserAccountRepository userAccountRepository,
    IPhotoRepository photoRepository)
    : IRequestHandler<ReminiscePageRequest, ReminiscePageResponse>
{
    private const int _dayRange = 16;
    private const int _reminisceCount = 6;
    private readonly Random _random = new();

    public async Task<ReminiscePageResponse> Handle(ReminiscePageRequest request, CancellationToken cancellationToken)
    {
        var user = await userAccountRepository.GetUserAccountOrNullAsync(request.User);
        if (user == null)
        {
            logger.LogInformation("No active user account, user [{RequestUserIdentityName}] is not valid", request.User.Identity?.Name);
            return new(false, ThumbnailSize.Small, [], false);
        }

        var photos = request.From == ReminiscePageRequest.FromYear
            ? await GetCurrentYearPhotosAsync(user, cancellationToken)
            : await GetPreviousYearPhotosAsync(user, cancellationToken);

        return new(
            true,
            ThumbnailSize.Large,
            photos.Select(p => new PhotoModel(p.PhotoId, p.AlbumSource?.Folder ?? "",
                p.AlbumSource?.IsDropboxSource ?? false, p.Filename ?? "", p.RelativePath ?? "",
                ThumbnailSize.Large.ToSize(), p.DateTaken ?? p.FileCreationDateTime, p.FileCreationDateTime,
                false, [], p.Latitude, p.Longitude, p.GeoLocality, p.GeoCity,
                p.GeoPrincipalSubdivision, p.GeoCountryName, p.Note)),
            true);
    }

    private async Task<List<Photo>> GetPreviousYearPhotosAsync(UserAccount user, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var photos = await photoRepository.GetPreviousYearPhotosAsync(user, now, _dayRange).ToListAsync(cancellationToken: cancellationToken);
        logger.LogDebug("Got {PhotoCount} photo(s) from previous years", photos.Count);

        if (photos.Count != 0)
        {
            logger.LogTrace("Photo dates: [{PhotoDates}]", string.Join(',', photos.Select(p => p.DateTaken?.ToString("yyyy-MM-dd"))));
            var dayDiffs = photos
                .Select(p => (Photo: p, DayDiff: Math.Abs((now.Ticks - (p.DateTaken ?? p.FileCreationDateTime).Ticks) / TimeSpan.TicksPerDay % 365)))
                .Select(d => (d.Photo, DayDiff: d.DayDiff > _dayRange ? 365 - d.DayDiff : d.DayDiff))
                .ToList();

            logger.LogTrace("Day diffs: [{DayDiffs}]", string.Join(',', dayDiffs.Select(dd => dd.DayDiff)));
            var upperBound = dayDiffs.Sum(d => d.DayDiff);
            photos = [.. dayDiffs.Shuffle().OrderBy(d =>
            {
                var r = _random.NextInt64(upperBound);
                if (r > d.DayDiff)
                    return _random.NextInt64(d.DayDiff);
                return r;
            })
            .Select(d => d.Photo)
            .Take(_reminisceCount)
            .OrderByDescending(p => p.DateTaken ?? p.FileCreationDateTime)];
        }

        return photos;
    }

    private async Task<List<Photo>> GetCurrentYearPhotosAsync(UserAccount user, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var photoIds = await photoRepository.GetIdsByDateRangeAsync(user, now.AddYears(-1).Date, now.AddDays(1).Date).ToHashSetAsync(cancellationToken: cancellationToken);
        var photos = await photoRepository.GetAsync(user, photoIds).ToListAsync(cancellationToken);
        logger.LogDebug("Got {PhotoCount} photo(s) from current year", photos.Count);

        if (photos.Count != 0)
        {
            logger.LogTrace("Photo dates: [{PhotoDates}]", string.Join(',', photos.Select(p => p.DateTaken?.ToString("yyyy-MM-dd"))));
            photos = [.. photos
                // TODO: would like to do something a bit better than random shuffling, for example an even spread, or perhaps a weighting towards older photos
                .Shuffle()
                .Take(_reminisceCount)
                .OrderByDescending(p => p.DateTaken ?? p.FileCreationDateTime)];
        }

        logger.LogDebug("Returned {PhotoCount} photos from current year", photos.Count);
        return photos;
    }
}