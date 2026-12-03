# File Storage Case Study — C#, DDD, Clean Architecture & Angular

A complete reference application demonstrating production **File Storage** patterns using **C# (.NET 10)**, **Domain-Driven Design (DDD)**, **Clean Architecture**, **FastEndpoints Vertical Slices**, **SQLite**, **MinIO (local S3)**, and **Angular 19**.

---

## Tech Stack

- **Backend:** .NET 10, C#, FastEndpoints + FluentValidation + Swagger, EF Core (SQLite), `AWSSDK.S3`
- **Frontend:** Angular 19 (Standalone Components, Signals, `HttpClient` + `HttpBackend` upload progress)
- **Object Storage:** MinIO in Docker (`:9000` S3 API + `:9001` Web Console) with automatic bucket & CORS provisioning

---

## Repository Structure

```text
.
├── docker-compose.yml               # Local MinIO S3 (:9000) + Console (:9001) + bucket/CORS init
├── backend/
│   ├── FileStorageWorkshop.slnx
│   ├── src/
│   │   ├── FileStorage.Domain/         # Pure C# DDD core (StoredFile Aggregate, Value Objects, Events)
│   │   ├── FileStorage.Application/    # Ports/Interfaces (IBlobStorage, IStoredFileRepository, IUnitOfWork)
│   │   ├── FileStorage.Infrastructure/ # internal sealed Adapters (S3BlobStorage, SQLite AppDbContext, Cleanup Worker)
│   │   └── FileStorage.Api/            # FastEndpoints Vertical Slices + DomainExceptionMiddleware
│   └── tests/
│       └── FileStorage.Tests/          # xUnit Domain & SQLite persistence test suite
└── frontend/                        # Thomas More styled Angular 19 SPA
```

---

## Prerequisites

- **.NET 10 SDK & ASP.NET Core 10 Runtime**
  - *Arch / CachyOS Linux note:* Install the ASP.NET Core runtime alongside `dotnet-sdk-10.0`:
    ```bash
    sudo pacman -S extra/aspnet-runtime-10.0 extra/aspnet-targeting-pack-10.0
    ```
- **Node.js 20+ (`npm`)** or **Bun 1.1+ (`bun`)**
- **Docker** with `docker compose`

---

## Quickstart

### 1. Start Local S3 (MinIO)
```bash
docker compose up -d
```
- **S3 API Endpoint:** `http://localhost:9000` (auto-provisions bucket `workshop-files` with CORS for `http://localhost:4200`)
- **MinIO Web Console:** `http://localhost:9001`
  - **Username:** `workshopadmin`
  - **Password:** `workshoppassword`

### 2. Run Tests & Start the .NET API (`:5000`)
```bash
cd backend
dotnet test
dotnet run --project src/FileStorage.Api
```
- **API Base URL:** `http://localhost:5000/api`
- **Swagger UI:** `http://localhost:5000/swagger`
- **SQLite Database:** Automatically created as `filestorage.db` on startup.

### 3. Start the Angular Frontend (`:4200`)
```bash
cd frontend
npm install && npm start
# or with Bun:
bun install && bun start
```
Open `http://localhost:4200` in your browser.

---

## Architecture Overview

### Clean Architecture + Vertical Slices

Clean Architecture governs **dependency direction** (`Infrastructure` classes are `internal sealed`, so API endpoints can only depend on `Application` ports and `Domain` models), while **FastEndpoints** organizes `FileStorage.Api` into self-contained **Vertical Slices**:

```mermaid
flowchart TD
    UI["Angular 19 SPA (:4200)"]
    Slices["FastEndpoints Vertical Slices (:5000)<br/>UploadStream · DownloadStream · InitiateUpload · ConfirmUpload · GetDownloadUrl · DeleteFile"]
    Ports["Application Ports<br/>IBlobStorage · IStoredFileRepository · IUnitOfWork"]
    Domain["Domain Layer (Pure C#)<br/>StoredFile Aggregate · Value Objects · Domain Events"]
    Infra["Infrastructure Adapters (internal sealed)<br/>S3BlobStorage · SQLite AppDbContext · AbandonedUploadCleanupService"]
    MinIO["MinIO S3 Container (:9000)"]
    DB[("SQLite (filestorage.db)")]

    UI -->|"JSON Commands / Multipart"| Slices
    UI -.->|"Direct PUT / GET (Presigned URL)"| MinIO
    Slices --> Ports
    Slices --> Domain
    Ports --> Domain
    Infra -.->|"implements"| Ports
    Infra --> MinIO
    Infra --> DB
```

### Claim-Check Pattern (Slice 2 — Direct-to-S3 Presigned Upload)

```mermaid
sequenceDiagram
    actor User
    participant NG as Angular SPA (:4200)
    participant API as C# FastEndpoints (:5000)
    participant DB as SQLite
    participant S3 as MinIO S3 (:9000)

    User->>NG: Drops "report.pdf"
    NG->>API: POST /api/files/presigned/initiate { fileName, contentType, sizeBytes }
    API->>DB: Save StoredFile (Status = PendingUpload)
    API-->>NG: { fileId, uploadUrl } (10-min SigV4 PUT URL)
    NG->>S3: Direct HTTP PUT binary to uploadUrl (0%..100% progress)
    S3-->>NG: 200 OK (ETag)
    NG->>API: POST /api/files/{fileId}/confirm
    API->>S3: HeadObject (verify existence, actual size & ETag)
    API->>DB: StoredFile.ConfirmUpload() -> Status = Available
    API-->>NG: 200 OK (StoredFileDto)
```

---

## API Endpoints

You can also exercise every route directly from [`backend/src/FileStorage.Api/FileStorage.Api.http`](backend/src/FileStorage.Api/FileStorage.Api.http):

| Method | Route | Vertical Slice | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/health` | `Health` | API readiness check |
| `GET` | `/api/files` | `ListFiles` | Lists active `StoredFile` records + allowed MIME types & max size |
| `POST` | `/api/files/stream` | `UploadStream` | **Slice 1:** Streams multipart upload through C# into S3 with compensating rollback |
| `GET` | `/api/files/{id}/stream` | `DownloadStream` | **Slice 1:** Streams S3 object bytes back through C# |
| `POST` | `/api/files/presigned/initiate` | `InitiateUpload` | **Slice 2:** Creates `PendingUpload` aggregate & returns Presigned S3 `PUT` URL |
| `POST` | `/api/files/{id}/confirm` | `ConfirmUpload` | **Slice 2:** Verifies S3 `HeadObject` metadata & transitions aggregate to `Available` |
| `GET` | `/api/files/{id}/download-url` | `GetDownloadUrl` | **Slice 3:** Generates a 5-min Presigned `GET` URL with `Content-Disposition` filename |
| `DELETE` | `/api/files/{id}` | `DeleteFile` | **Slice 3:** Marks aggregate `Deleted` & dispatches `FileDeletedDomainEvent` to delete S3 blob |

---

## Interactive "Break-It" Experiments to Try

1. **Test Domain Guardrails:** Rename any file to `malware.exe` and drop it into the Angular uploader — `DomainExceptionMiddleware` returns an RFC 7807 `400 Bad Request` (`File.UnsupportedContentType`).
2. **Confirm Before Uploading (`409 Conflict`):** Using `FileStorage.Api.http`, call `POST /api/files/presigned/initiate` and immediately call `POST /api/files/{id}/confirm` without `PUT`ting to MinIO — `HeadObject` catches the missing blob!
3. **Tamper With `Content-Type` (`403 SignatureDoesNotMatch`):** `PUT` to a presigned `uploadUrl` using a different `Content-Type` header than the one declared during `/initiate` — MinIO rejects the signature mismatch.
4. **Trigger the Famous Angular `AuthInterceptor` Bug (`400 Bad Request`):** In `frontend/src/app/services/file-storage.service.ts`, swap `this.rawS3Http.request(putReq)` to `this.apiHttp.request(putReq)`. Watch MinIO reject the request in DevTools because `Authorization: Bearer ...` collides with AWS SigV4 query-string authentication (`HttpBackend` bypasses interceptors cleanly).

---

## Key S3 Pitfalls Solved in This Repo

- **SigV4 `Host` Header Signing:** Both C# (`:5000`) and Angular (`:4200`) address MinIO via `http://localhost:9000` so the signed `Host` header matches what the browser sends.
- **`ForcePathStyle = true` & `Protocol.HTTP`:** Configured in `S3BlobStorage` so `AWSSDK.S3` uses path-style HTTP URLs locally instead of defaulting to `https://workshop-files.localhost:9000`.
- **Friendly Download Filenames:** `ResponseHeaderOverrides.ContentDisposition` ensures presigned downloads save under `OriginalName` (`report.pdf`) rather than the internal GUID `StorageKey`.
- **Orphaned Upload Cleanup:** `AbandonedUploadCleanupService` sweeps unconfirmed `PendingUpload` tickets older than 30 minutes and removes any orphaned S3 blobs via `FileDeletedDomainEvent`.
