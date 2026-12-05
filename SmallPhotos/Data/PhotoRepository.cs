using System.Drawing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmallPhotos.Model;

namespace SmallPhotos.Data;

public class PhotoRepository(ILogger<PhotoRepository> logger, TimeProvider timeProvider, SqliteDataContext context)
    : IPhotoRepository
{
    public Task<Photo?> GetAsync(UserAccount user, long photoId) =>
        context
            .Photos!
            .Include(p => p.AlbumSource)
            .FirstOrDefaultAsync(p =>
                p.PhotoId == photoId &&
                p.AlbumSource!.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null);

    public IQueryable<Photo> GetAsync(UserAccount user, IEnumerable<long> photoIds)
        => context
            .Photos
            .Include(p => p.AlbumSource)
            .Where(p =>
                photoIds.Contains(p.PhotoId) &&
                p.AlbumSource!.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null);

    public Task<Photo?> GetAsync(UserAccount user, AlbumSource album, string? filename, string? filepath) =>
        context
            .Photos!
            .Include(p => p.AlbumSource)
            .FirstOrDefaultAsync(p =>
                p.Filename == filename &&
                (string.IsNullOrEmpty(p.RelativePath) ? "" : p.RelativePath) == (string.IsNullOrEmpty(filepath) ? "" : filepath) &&
                p.AlbumSource!.AlbumSourceId == album.AlbumSourceId &&
                p.AlbumSource.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null);

    public IQueryable<Photo> GetAll(UserAccount user) =>
        context
            .Photos!
            .Include(p => p.AlbumSource)
            .AsNoTracking()
            .Where(p =>
                p.AlbumSource!.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null)
            .OrderByDescending(p => p.DateTaken ?? p.FileCreationDateTime);

    public Task<List<Photo>> GetAllAsync(AlbumSource album) =>
        context
            .Photos!
            .Where(p =>
                p.AlbumSourceId == album.AlbumSourceId &&
                p.DeletedDateTime == null)
            .OrderBy(p => p.FileCreationDateTime)
            .ToListAsync();

    public Task<Thumbnail?> GetThumbnailAsync(Photo photo, ThumbnailSize size) =>
        context
            .Thumbnails!
            .FirstOrDefaultAsync(t => t.PhotoId == photo.PhotoId && t.ThumbnailSize == size);

    public async Task<Photo> AddAsync(AlbumSource album, FileInfo file, Size imageSize, DateTime? dateTaken, string? relativePath,
        double? latitude, double? longitude)
    {
        var photo = context.Photos!.Add(new()
        {
            AlbumSource = album,
            Filename = file.Name,
            RelativePath = relativePath ?? album.Folder.GetRelativePath(file),
            FileCreationDateTime = file.CreationTimeUtc,
            FileModificationDateTime = file.LastWriteTimeUtc,
            DateTaken = dateTaken,
            Width = imageSize.Width,
            Height = imageSize.Height,
            Latitude = latitude,
            Longitude = longitude
        });
        await context.SaveChangesAsync();
        return photo.Entity;
    }

    public Task UpdateAsync(Photo photo, FileInfo file, Size imageSize, DateTime? dateTaken, double? latitude, double? longitude)
    {
        photo.FileCreationDateTime = file.CreationTimeUtc;
        photo.FileModificationDateTime = file.LastWriteTimeUtc;
        photo.DateTaken = dateTaken;
        photo.Width = imageSize.Width;
        photo.Height = imageSize.Height;
        photo.Latitude = latitude;
        photo.Longitude = longitude;
        photo.LastUpdateDateTime = timeProvider.GetUtcNow().DateTime;

        return context.SaveChangesAsync();
    }

    public Task SaveAsync(Photo photo)
    {
        photo.LastUpdateDateTime = timeProvider.GetUtcNow().DateTime;
        return context.SaveChangesAsync();
    }

    public async Task<Thumbnail> SaveThumbnailAsync(Photo photo, ThumbnailSize size, byte[] image)
    {
        logger.LogDebug("Saving thumbnail of size {Size} for photo {PhotoId}", size, photo.PhotoId);
        Thumbnail thumbnail = new()
        {
            Photo = photo,
            ThumbnailSize = size,
            ThumbnailImage = image
        };

        context.Thumbnails!.RemoveRange(context.Thumbnails.Where(t => t.PhotoId == photo.PhotoId && t.ThumbnailSize == size));
        context.Thumbnails.Add(thumbnail);
        await context.SaveChangesAsync();
        return thumbnail;
    }

    public Task DeleteAsync(Photo photo)
    {
        photo.DeletedDateTime = timeProvider.GetUtcNow().DateTime;
        context.Thumbnails!.RemoveRange(context.Thumbnails.Where(t => t.PhotoId == photo.PhotoId));
        return context.SaveChangesAsync();
    }

    public IQueryable<Photo> GetAllStarred(UserAccount user) =>
        context.StarredPhotos!
            .Include(s => s.Photo).ThenInclude(p => p!.AlbumSource)
            .AsNoTracking()
            .Where(s =>
                s.UserAccountId == user.UserAccountId &&
                s.Photo!.DeletedDateTime == null &&
                s.Photo.AlbumSource!.DeletedDateTime == null)
            .Select(s => s.Photo!)
            .OrderByDescending(p => p.DateTaken ?? p.FileCreationDateTime);

    public Task<List<Photo>> GetStarredAsync(UserAccount user, ISet<long> photoIds) =>
        context.StarredPhotos!
            .Where(s => s.UserAccountId == user.UserAccountId && photoIds.Contains(s.PhotoId))
            .Select(s => s.Photo!)
            .ToListAsync();

    public async Task StarAsync(UserAccount user, Photo photo)
    {
        if (await context.StarredPhotos!.AnyAsync(s => s.UserAccountId == user.UserAccountId && s.PhotoId == photo.PhotoId))
        {
            logger.LogInformation("Photo {PhotoId} is already starred for user {UserAccountId}, nothing to do", photo.PhotoId, user.UserAccountId);
            return;
        }

        context.StarredPhotos!.Add(new() { UserAccount = user, Photo = photo });
        await context.SaveChangesAsync();
    }

    public Task UnstarAsync(UserAccount user, Photo photo)
    {
        context.StarredPhotos!.RemoveRange(context.StarredPhotos.Where(s => s.UserAccountId == user.UserAccountId && s.PhotoId == photo.PhotoId));
        return context.SaveChangesAsync();
    }

    public Task<List<PhotoTag>> GetTagsAsync(UserAccount user, Photo photo) =>
        context.PhotoTags!
            .Where(t => t.UserAccountId == user.UserAccountId && t.PhotoId == photo.PhotoId)
            .OrderBy(t => t.Tag.ToLower())
            .ToListAsync();

    public async Task<IEnumerable<(string, int)>> GetTagsAndCountAsync(UserAccount user) =>
        (await context.PhotoTags!
            .Where(t => t.UserAccountId == user.UserAccountId)
            .GroupBy(t => t.Tag)
            .Select(t => new { Tag = t.Key, PhotoCount = t.Count() })
            .OrderByDescending(t => t.PhotoCount)
            .ThenBy(t => t.Tag.ToLower())
            .ToListAsync()
        ).Select(t => (t.Tag, t.PhotoCount));

    public IQueryable<Photo> GetAllWithTag(UserAccount user, string tag) =>
        context.PhotoTags!
            .Include(t => t.Photo).ThenInclude(p => p!.AlbumSource)
            .AsNoTracking()
            .Where(t =>
                t.UserAccountId == user.UserAccountId &&
                t.Tag == tag &&
                t.Photo!.DeletedDateTime == null &&
                t.Photo.AlbumSource!.DeletedDateTime == null)
            .Select(t => t.Photo!)
            .OrderByDescending(p => p.DateTaken ?? p.FileCreationDateTime);

    public Task AddTagAsync(UserAccount user, Photo photo, string tag)
    {
        context.PhotoTags!.Add(new()
        {
            UserAccount = user,
            Photo = photo,
            Tag = tag.Trim(),
            CreatedDateTime = timeProvider.GetUtcNow().DateTime
        });
        return context.SaveChangesAsync();
    }

    public Task DeleteTagsAsync(UserAccount user, Photo photo)
    {
        context.PhotoTags!.RemoveRange(context.PhotoTags!.Where(t => t.UserAccountId == user.UserAccountId && t.PhotoId == photo.PhotoId));
        return context.SaveChangesAsync();
    }

    public Task AddNoteAsync(UserAccount user, Photo photo, string note)
    {
        var newNoteValue = note.Trim();
        if (newNoteValue == "")
            newNoteValue = null;

        if (photo.Note == newNoteValue)
        {
            logger.LogDebug("Note [{NewNoteValue}] not changed, nothing to save", newNoteValue);
            return Task.CompletedTask;
        }

        photo.Note = newNoteValue;
        photo.LastUpdateDateTime = timeProvider.GetUtcNow().DateTime;
        return context.SaveChangesAsync();
    }

    public IAsyncEnumerable<long> GetIdsByDateRangeAsync(UserAccount user, DateTime from, DateTime to)
        => context
            .Photos
            .Include(p => p.AlbumSource)
            .Where(p =>
                p.AlbumSource!.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null &&
                p.CreatedDateTime >= from &&
                p.CreatedDateTime <= to
            )
            .Select(p => p.PhotoId)
            .AsAsyncEnumerable();

    public IAsyncEnumerable<Photo> GetPreviousYearPhotosAsync(UserAccount user, DateTimeOffset forDate, int dayRange)
        => context
            .Photos
            .Include(p => p.AlbumSource)
            .Where(p =>
                p.AlbumSource!.UserAccountId == user.UserAccountId &&
                p.AlbumSource.DeletedDateTime == null &&
                p.DeletedDateTime == null &&
                forDate.Ticks - (p.DateTaken ?? p.FileCreationDateTime).Ticks > ((TimeSpan.TicksPerDay * 365) - dayRange) &&
                (
                    Math.Abs((forDate.Ticks - (p.DateTaken ?? p.FileCreationDateTime).Ticks) / TimeSpan.TicksPerDay % 365) <= dayRange ||
                    Math.Abs((forDate.Ticks - (p.DateTaken ?? p.FileCreationDateTime).Ticks) / TimeSpan.TicksPerDay % 365) >= 365 - dayRange
                )
            )
            .AsAsyncEnumerable();

    public IAsyncEnumerable<Photo> GetWithGeoLookupRequiredAsync(int maxResultCount)
        => context
            .Photos
            .Include(p => p.AlbumSource)
            .Where(p =>
                p.AlbumSource!.DeletedDateTime == null &&
                p.DeletedDateTime == null &&
                !(p.IsGeoLookupCompleted ?? false) &&
                p.Latitude != null &&
                p.Longitude != null
            )
            .OrderByDescending(p => p.PhotoId)
            .Take(maxResultCount)
            .AsAsyncEnumerable();
}
