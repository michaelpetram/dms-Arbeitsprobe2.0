using Core.Service;
using System;
using System.Collections.Generic;
using System.Text;

namespace Service
{

    public interface IFileStorage
    {
        /// <summary>Streams the content to storage and returns its key, size and SHA-256 (lowercase hex).</summary>
        Task<StoredFile> SaveAsync(Stream content, CancellationToken ct = default);

        /// <summary>Opens the stored file for streaming. Dispose the stream when done.</summary>
        Task<Stream> OpenReadAsync(string key, CancellationToken ct = default);

        Task DeleteAsync(string key, CancellationToken ct = default);
    }
}
