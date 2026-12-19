using System.Security.Cryptography;
using Core.Service;
using Microsoft.Extensions.Options;

// Each test class instance gets its own temp folder, which is deleted afterwards.

public class DiskFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dfs-tests-" + Guid.NewGuid().ToString("N"));
    private readonly DiskFileStorage _storage;

    public DiskFileStorageTests()
    {
        _storage = new DiskFileStorage(Options.Create(new DiskStorageOptions
        {
            RootPath = _root,
            MaxFileBytes = 1024            // small limit so the "too large" test stays fast
        }));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private static MemoryStream Bytes(byte[] data) => new(data);

    [Fact]
    public async Task Save_returns_correct_size_and_sha256()
    {
        byte[] data = "hello invoice"u8.ToArray();

        var stored = await _storage.SaveAsync(Bytes(data));

        Assert.Equal(data.Length, stored.Size);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(), stored.Sha256);
        Assert.Matches("^[0-9a-f]{32}$", stored.Key);
    }

    [Fact]
    public async Task Saved_file_can_be_read_back_unchanged()
    {
        byte[] data = RandomNumberGenerator.GetBytes(500);

        var stored = await _storage.SaveAsync(Bytes(data));

        await using var read = await _storage.OpenReadAsync(stored.Key);
        using var copy = new MemoryStream();
        await read.CopyToAsync(copy);

        Assert.Equal(data, copy.ToArray());
    }

    [Fact]
    public async Task Same_content_gets_different_keys()
    {
        byte[] data = "same"u8.ToArray();

        var a = await _storage.SaveAsync(Bytes(data));
        var b = await _storage.SaveAsync(Bytes(data));

        Assert.NotEqual(a.Key, b.Key);
        Assert.Equal(a.Sha256, b.Sha256);
    }

    [Fact]
    public async Task File_over_the_limit_is_rejected_and_leaves_nothing_on_disk()
    {
        byte[] tooBig = new byte[2048];      // limit is 1024

        await Assert.ThrowsAsync<InvalidDataException>(() => _storage.SaveAsync(Bytes(tooBig)));

        string[] leftovers = Directory.GetFiles(_root, "*", SearchOption.AllDirectories);
        Assert.Empty(leftovers);             // no final file and no .tmp file
    }

    [Fact]
    public async Task Delete_removes_the_file()
    {
        var stored = await _storage.SaveAsync(Bytes("x"u8.ToArray()));

        await _storage.DeleteAsync(stored.Key);

        await Assert.ThrowsAsync<FileNotFoundException>(async () => await _storage.OpenReadAsync(stored.Key));
    }

    [Fact]
    public async Task Delete_of_an_unknown_key_does_not_throw()
    {
        await _storage.DeleteAsync(Guid.NewGuid().ToString("N"));
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("..\\..\\windows\\system32")]
    [InlineData("short")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]   // right length, not hex
    [InlineData("")]
    public async Task Invalid_keys_are_rejected(string key)
    {
        await Assert.ThrowsAsync<ArgumentException>(async () => await _storage.OpenReadAsync(key));
        await Assert.ThrowsAsync<ArgumentException>(() => _storage.DeleteAsync(key));
    }
}
