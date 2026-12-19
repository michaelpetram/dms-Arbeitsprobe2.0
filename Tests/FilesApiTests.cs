// Integration tests: the real API runs in memory (no port, no certificate, no Postman).
//
// PREREQUISITE: add this line at the very bottom of the API project's Program.cs
// (top-level statements hide the Program class from the test project):
//
//     public partial class Program { }
//
// ADAPT the lines marked "ADAPT": your entity names for the folder that uploads must belong to.
// With EF Core 9 or newer, the factory below also removes IDbContextOptionsConfiguration<AppDbContext>.

using Core.Entities;
using Core.Service;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

public class ApiFactory : WebApplicationFactory<Program1>
{
    // SQLite in-memory lives only while this connection is open. (Do NOT use the EF Core InMemory provider:
    // it has no transactions, and CreateAsync uses one.)
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "api-tests-" + Guid.NewGuid().ToString("N"));

    // The folder every test uploads into.
    public static readonly Guid FolderId = Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.ConfigureServices(services =>
        {
            // Replace the real database with SQLite in memory.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextFactory<AppDbContext>>();
#pragma warning disable EF1001
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
#pragma warning restore EF1001
            services.RemoveAll<AppDbContext>();
            services.AddDbContextFactory<AppDbContext>(o => o.UseSqlite(_connection));

            // Store uploads in a temp folder instead of the real storage folder.
            services.Configure<DiskStorageOptions>(o => o.RootPath = StorageRoot);

            // Create the schema and the folder the uploads belong to.
            using var provider = services.BuildServiceProvider();
            using var db = provider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();
            db.Database.EnsureCreated();
           
            db.Folders.Add(new Folder { Id = FolderId, Name = "tests"});   // ADAPT: your folder entity
            db.SaveChanges();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        _connection.Dispose();
        if (Directory.Exists(StorageRoot))
            Directory.Delete(StorageRoot, recursive: true);
    }
}

public class FilesApiTests : IClassFixture<ApiFactory>
{
    private record Created(Guid Id, string Name, Guid FolderId);

    private readonly HttpClient _client;

    public FilesApiTests(ApiFactory factory) => _client = factory.CreateClient();

    private static MultipartFormDataContent UploadForm(byte[] bytes, string fileName, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        var form = new MultipartFormDataContent();
        form.Add(file, "file", fileName);
        form.Add(new StringContent(ApiFactory.FolderId.ToString()), "folderId");
        return form;
    }

    [Fact]
    public async Task Upload_then_download_returns_the_same_bytes()
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes("test content " + Guid.NewGuid());

        using var form = UploadForm(bytes, "hello.txt", "text/plain");
        var upload = await _client.PostAsync("/api/files", form);

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var created = await upload.Content.ReadFromJsonAsync<Created>();
        Assert.Equal("hello.txt", created!.Name);

        var download = await _client.GetAsync($"/api/files/{created.Id}/content");

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("text/plain", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Upload_strips_a_path_from_the_file_name()
    {
        //todo is text allowed or only pdf?
        using var form = UploadForm("x"u8.ToArray(), @"..\..\evil.txt", "text/plain");

        var upload = await _client.PostAsync("/api/files", form);
        var created = await upload.Content.ReadFromJsonAsync<Created>();

        Assert.Equal("evil.txt", created!.Name);
    }

    [Fact]
    public async Task Upload_without_a_file_returns_400()
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(ApiFactory.FolderId.ToString()), "folderId" }
        };

        var response = await _client.PostAsync("/api/files", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Download_of_an_unknown_id_returns_404()
    {
        var response = await _client.GetAsync($"/api/files/1");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
   
}
