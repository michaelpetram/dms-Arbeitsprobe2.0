# dms-arbeitsprobe


![CI](https://github.com/YOUR-USER/dms-arbeitsprobe/actions/workflows/ci.yml/badge.svg)

A small **document management system** built as a work sample: upload documents, store them safely,
and extract company, invoice number and line items from invoices (PDF text layer first, OCR as fallback).

<!-- TODO: add a screenshot or short GIF of the Blazor UI here, e.g. docs/screenshot.png -->

## What it shows

- **Layered .NET architecture**: Blazor frontend, REST API, domain/services, EF Core data layer
- **REST API design**: multipart streaming upload, paging and search, async job pattern (`202 Accepted` + polling)
- **Large files done right**: streamed to disk (no `byte[]`), SHA-256 and size while writing, atomic rename, metadata in the database
- **Invoice extraction**: PdfPig for PDFs with a text layer, Tesseract OCR for scans, coordinate-based line-item parser
- **Tests**: unit tests, storage tests, in-memory API integration tests

## Architecture

```mermaid
flowchart LR
    B[Browser] -- SignalR --> Web["Web<br/>Blazor Server"]
    Web -- "HTTPS / JSON" --> Api["Api<br/>ASP.NET Core REST"]
    Api --> Core["Core<br/>entities + services"]
    Core --> SQL-Server
    Api -.-> Web
    Web -.-> Contracts["Contracts<br/>shared DTOs"]
    Api -.-> Contracts
```

The frontend never touches the database: it only talks to the API over HTTP and shares DTOs through `Dms.Contracts`.

## Project structure

| Project | Purpose |
|---|---|
| `src/Dms.Web` | Blazor Server UI (list, search, upload, download) |
| `src/Dms.Api` | REST API, OpenAPI, upload/download and invoice jobs |
| `src/Dms.Contracts` | Request/response DTOs shared by Web and Api |
| `src/Dms.Core` | Entities, service interfaces, business logic |
| `tests/Dms.Tests` | xUnit tests |
| `samples/Dms.CliClient` | Console client showing the API from another project |

## API

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/files?search=&page=&pageSize=` | List files (paged) |
| `POST` | `/api/files` | Upload (`multipart/form-data`: `file`, `folderId`) |
| `GET` | `/api/files/{id}/content` | Download (range requests supported) |
| `POST` | `/api/invoices` | Submit an invoice for extraction, returns a job id |
| `GET` | `/api/invoices/{id}` | Job status and result (company, invoice number, line items) |

```bash
curl -F "file=@sample-invoice.pdf" https://localhost:7267/api/invoices
curl https://localhost:7267/api/invoices/<job-id>
```

<!-- TODO: link the OpenAPI/Swagger UI here once it is enabled, e.g. https://localhost:7267/swagger -->

## Getting started

**Prerequisites:** .NET SDK (see `global.json` or the project files), SQL Server or LocalDB, a trusted dev certificate.

```bash
git clone https://github.com/YOUR-USER/dms-arbeitsprobe.git
cd dms-arbeitsprobe

dotnet dev-certs https --trust

# connection string stays out of git
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>" --project src/Dms.Api

# create the database
dotnet ef database update --project src/Dms.Data --startup-project src/Dms.Api

# OCR language data (not committed): download eng.traineddata and deu.traineddata
# from https://github.com/tesseract-ocr/tessdata_fast into src/Dms.Api/tessdata/

dotnet run --project src/Dms.Api     # terminal 1
dotnet run --project src/Dms.Web     # terminal 2
```

Set `Api:BaseUrl` in `src/Dms.Web/appsettings.json` to the HTTPS address the API prints on startup.

#SQL-Server docker pull mcr.microsoft.com/mssql/server:2025-latest

ACCEPT_EULA yes SA_PASSWORD Pass@Word1 Host port 0

#EntityFramework add-migration migrationName -Context ContextName update-Database -Context ContextName

#RegEdit reg add "HKCU\Software\Classes\myoffice" /ve /d "URL:My Office Protocol" /f reg add "HKCU\Software\Classes\myoffice" /v "URL Protocol" /d "" /f reg add "HKCU\Software\Classes\myoffice\shell\open\command" /ve /d ""myoffice.exe" "%1"" /f *@



## Design decisions

- **Web talks to the API only.** Clear boundary, the API can be used by other clients (see the console sample).
- **Files on disk, metadata in the database.** Keeps the database small and backups fast. Uploads are streamed, hashed while written, and published with an atomic rename. A failed database save removes the file again.
- **Digital PDF first, OCR second.** A PDF with a text layer is read exactly, with no OCR errors. Only scans are rendered and sent to Tesseract.
- **One background worker for OCR.** OCR is CPU heavy, so uploads return `202` immediately and the UI stays responsive.
- **SQLite instead of the EF InMemory provider in tests.** The InMemory provider ignores transactions and constraints, which this code relies on.

## Tests

```bash
dotnet test
```

## Known limitations / roadmap

- [ ] Authentication and authorization
- [ ] Scanned PDFs: only page 1 is processed
- [ ] Virus scanning for uploads
- [ ] Blob storage implementation behind `IFileStorage`
- [ ] Line-item parser is heuristic: unusual invoice layouts need tuning

## License

MIT, see [LICENSE](LICENSE).
