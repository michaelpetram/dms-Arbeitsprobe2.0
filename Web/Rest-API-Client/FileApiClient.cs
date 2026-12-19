
using Contracts.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Web.Rest_API_Client;
using static System.Collections.Specialized.BitVector32;

namespace Rest_API_Client
{
    
    // Typed HttpClient that talks to the files REST API (GET/POST /api/files, GET /api/files/{id}/content).
    //
    // ---- appsettings.json (Blazor project) ------------------------------------------------------
    // "Api": { "BaseUrl": "https://localhost:7267" }        // the port your API project listens on
    //
    // ---- Program.cs (Blazor project) ------------------------------------------------------------
    // builder.Services.AddHttpClient<FilesApiClient>(c =>
    // {
    //     c.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"]!);
    //     c.Timeout = TimeSpan.FromMinutes(10);      // large uploads need more than the default 100 s
    // });
    //
    // AddHttpClient pools and reuses connections. Do NOT write "new HttpClient()" in components:
    // that is what exhausts sockets ("Pufferspeicher fehlte"). Start both projects (API + Blazor).
    // No CORS needed: Blazor Server calls the API from the server, not from the browser.
    // ----------------------------------------------------------------------------------------------


    public record FileListItem(Guid Id, string Name, Guid FolderId, long? Size);   // match what GetFilesAsync returns
    public record UploadedFile(Guid Id, string Name, Guid FolderId);

    
    public class FileApiClient(HttpClient http, AuthSession session)
    {

        private async Task PrepareAsync()
        {
            string? token = await session.GetAccessTokenAsync();

            http.DefaultRequestHeaders.Authorization =
                token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        }


        /// <summary>GET /api/files?search=&amp;page=&amp;pageSize=</summary>
        public async Task<List<FileEntryDto>> GetFilesAsync(int page,
                                                            CancellationToken ct = default)
        {
            await PrepareAsync();

            string baseAddress=http.BaseAddress?.ToString() ?? throw new InvalidOperationException("HttpClient BaseAddress is null.");
            string url = $"api/files?page={page}";
            url = $"{baseAddress}{url}";
            //if (!string.IsNullOrWhiteSpace(search))
            //    url += $"&search={Uri.EscapeDataString(search)}";

            return await http.GetFromJsonAsync<List<FileEntryDto>>(url, ct) ?? new();
        }

        /// <summary>POST /api/files (multipart/form-data). The stream is sent as it is read: no byte[].</summary>
        public async Task<UploadedFile> UploadAsync(Stream content, string fileName, string? contentType,
                                                    Guid folderId, CancellationToken ct = default)
        {
            await PrepareAsync();

            using var form = new MultipartFormDataContent();

            var file = new StreamContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);

            form.Add(file, "file", fileName);
            form.Add(new StringContent(folderId.ToString()), "folderId");

            using var response = await http.PostAsync("/api/files", form, ct);

            if (!response.IsSuccessStatusCode)
                throw new ApiException(response.StatusCode, await response.Content.ReadAsStringAsync(ct));

            return (await response.Content.ReadFromJsonAsync<UploadedFile>(ct))!;
        }

        /// <summary>GET /api/files/{id}/content as a stream (headers first, body is streamed).</summary>
        public async Task<Stream> OpenDownloadAsync(Guid id, CancellationToken ct = default)
        {
            await PrepareAsync();
            var response = await http.GetAsync($"/api/files/{id}/content", HttpCompletionOption.ResponseHeadersRead, ct);

            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(ct);
                response.Dispose();
                throw new ApiException(response.StatusCode, body);
            }

            return await response.Content.ReadAsStreamAsync(ct);
        }

        internal async Task<List<FileEntryDto>> ListVersionsAsync(Guid fileEntryId)
        {
            throw new NotImplementedException();
        }

        internal async Task<FileVersionDto> GetVersionAsync1(Guid id, object currentVersionId)
        {
            throw new NotImplementedException();
        }

        internal async Task<FileVersionDto> GetVersionAsync(object fileEntryId, object versionNumber)
        {
            throw new NotImplementedException();
        }

        internal void UpdateFile(FileEntryDto? file)
        {
            throw new NotImplementedException();
        }

        internal async Task AddVersionAsync(Guid fileId, byte[] bytes, string comment, string v)
        {
            throw new NotImplementedException();
        }
    }
}
