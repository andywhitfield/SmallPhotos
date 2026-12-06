using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using SmallPhotos.Data;
using SmallPhotos.Model;
using SmallPhotos.Web.Model.Gallery;

namespace SmallPhotos.Web.Tests.Controllers.Api;

[TestClass]
public class PhotoApiControllerTests
{
    private readonly IntegrationTestWebApplicationFactory _factory = new();

    [TestInitialize]
    public async Task InitializeAsync()
    {
        await using var serviceScope = _factory.Services.CreateAsyncScope();

        var context = serviceScope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        var userAccount = context.UserAccounts!.Add(new() { Email = "test-user-1" });
        await context.SaveChangesAsync();
    }

    [TestMethod]
    public async Task Can_submit_new_note()
    {
        EntityEntry<Photo>? photo = null;
        await ConfigureDbContextAsync(async context =>
        {
            var testUser = await context.UserAccounts.SingleAsync();
            var album = context.AlbumSources.Add(new() { UserAccount = testUser });
            photo = context.Photos.Add(new() { AlbumSource = album.Entity });
        });
        Assert.IsNotNull(photo);

        using var client = _factory.CreateClient();
        using var response = await client.PostAsync($"/api/photoapi/note/{photo.Entity.PhotoId}", new StringContent(JsonSerializer.Serialize(new AddNoteRequest { Note = "new note value" }), Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        Assert.AreEqual("new note value", (await dbContext.Photos.FindAsync(photo.Entity.PhotoId))?.Note);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public async Task Can_submit_empty_note(string? note)
    {
        EntityEntry<Photo>? photo = null;
        await ConfigureDbContextAsync(async context =>
        {
            var testUser = await context.UserAccounts.SingleAsync();
            var album = context.AlbumSources.Add(new() { UserAccount = testUser });
            photo = context.Photos.Add(new() { AlbumSource = album.Entity, Note = "current note value" });
        });
        Assert.IsNotNull(photo);

        using var client = _factory.CreateClient();
        using var response = await client.PostAsync($"/api/photoapi/note/{photo.Entity.PhotoId}", new StringContent(JsonSerializer.Serialize(new AddNoteRequest { Note = note }), Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        Assert.IsNull((await dbContext.Photos.FindAsync(photo.Entity.PhotoId))?.Note);
    }

    [TestMethod]
    public async Task Cannot_submit_note_for_other_users_photo()
    {
        EntityEntry<Photo>? otherUsersPhoto = null;
        await ConfigureDbContextAsync(async context =>
        {
            var otherUser = context.UserAccounts.Add(new() { Email = "other-user" });
            var album = context.AlbumSources.Add(new() { UserAccount = otherUser.Entity });
            otherUsersPhoto = context.Photos.Add(new() { AlbumSource = album.Entity, Note = "current note" });
        });
        Assert.IsNotNull(otherUsersPhoto);

        using var client = _factory.CreateClient();
        using var response = await client.PostAsync($"/api/photoapi/note/{otherUsersPhoto.Entity.PhotoId}", new StringContent(JsonSerializer.Serialize(new AddNoteRequest { Note = "new note value" }), Encoding.UTF8, "application/json"));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        Assert.AreEqual("current note", (await dbContext.Photos.FindAsync(otherUsersPhoto.Entity.PhotoId))?.Note);
    }

    private async Task ConfigureDbContextAsync(Func<SqliteDataContext, Task> configure)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SqliteDataContext>();
        await configure(dbContext);
        await dbContext.SaveChangesAsync();
    }
}