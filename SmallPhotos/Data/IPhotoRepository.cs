using System.Drawing;
using SmallPhotos.Model;

namespace SmallPhotos.Data;

public interface IPhotoRepository
{
    Task<Photo?> GetAsync(UserAccount user, long photoId);
    IQueryable<Photo> GetAsync(UserAccount user, IEnumerable<long> photoIds);
    Task<Photo?> GetAsync(UserAccount user, AlbumSource album, string? filename, string? filepath);
    IQueryable<Photo> GetAll(UserAccount user);
    Task<List<Photo>> GetAllAsync(AlbumSource album);
    Task<Thumbnail?> GetThumbnailAsync(Photo photo, ThumbnailSize size);
    Task<Photo> AddAsync(AlbumSource album, FileInfo file, Size imageSize, DateTime? dateTaken, string? relativePath, double? latitude, double? longitude);
    Task UpdateAsync(Photo photo, FileInfo file, Size imageSize, DateTime? dateTaken, double? latitude, double? longitude);
    Task SaveAsync(Photo photo);
    Task<Thumbnail> SaveThumbnailAsync(Photo photo, ThumbnailSize size, byte[] image);
    Task DeleteAsync(Photo photo);
    IQueryable<Photo> GetAllStarred(UserAccount user);
    Task<List<Photo>> GetStarredAsync(UserAccount user, ISet<long> photoIds);
    Task StarAsync(UserAccount user, Photo photo);
    Task UnstarAsync(UserAccount user, Photo photo);
    Task<List<PhotoTag>> GetTagsAsync(UserAccount user, Photo photo);
    Task<IEnumerable<(string, int)>> GetTagsAndCountAsync(UserAccount user);
    IQueryable<Photo> GetAllWithTag(UserAccount user, string tag);
    Task AddTagAsync(UserAccount user, Photo photo, string tag);
    Task DeleteTagsAsync(UserAccount user, Photo photo);
    Task AddNoteAsync(UserAccount user, Photo photo, string note);
    IAsyncEnumerable<long> GetIdsByDateRangeAsync(UserAccount user, DateTime from, DateTime to);
    IAsyncEnumerable<Photo> GetPreviousYearPhotosAsync(UserAccount user, DateTimeOffset forDate, int dayRange);
    IAsyncEnumerable<Photo> GetWithGeoLookupRequiredAsync(int maxResultCount);
}