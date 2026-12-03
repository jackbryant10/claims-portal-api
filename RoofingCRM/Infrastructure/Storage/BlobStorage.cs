using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Options;

namespace RoofingCRM.Infrastructure.Storage;

public sealed class BlobStorageOptions
{
    public const string Section = "AzureStorage";

    public string ConnectionString { get; set; } = "";
    public string Container { get; set; } = "claim-files";
    public int UploadUrlMinutes { get; set; } = 15;
    public int DownloadUrlMinutes { get; set; } = 10;
    public long MaxUploadBytes { get; set; } = 100 * 1024 * 1024;

    /// <summary>Origins allowed to PUT/GET blobs directly from the browser (set on the storage account).</summary>
    public string[] CorsAllowedOrigins { get; set; } = [];
}

/// <summary>
/// Files never pass through the API. The browser uploads and downloads with
/// short-lived SAS URLs that this class creates.
/// Locally (Azurite) and with an account-key connection string the SAS is signed
/// with the account key. In Azure, switch to a user delegation SAS with managed
/// identity so no account key is stored.
/// </summary>
public sealed class BlobStorage(BlobServiceClient service, IOptions<BlobStorageOptions> options)
{
    private readonly BlobStorageOptions _options = options.Value;

    public string Container => _options.Container;

    public (Uri Url, DateTimeOffset ExpiresAt) GetUploadUrl(string blobName)
        => GetSas(blobName, BlobSasPermissions.Create | BlobSasPermissions.Write, _options.UploadUrlMinutes, null);

    /// <summary>
    /// Read URL. By default the browser downloads the file. With <paramref name="inlineContentType"/> it shows
    /// the file instead (previews): the URL then also sets the Content-Type, because uploads don't store one.
    /// </summary>
    public (Uri Url, DateTimeOffset ExpiresAt) GetDownloadUrl(string container, string blobName, string downloadFileName,
        string? inlineContentType = null)
        => GetSas(blobName, BlobSasPermissions.Read, _options.DownloadUrlMinutes, downloadFileName, container, inlineContentType);

    /// <summary>Returns the blob's size, or null if it was never uploaded.</summary>
    public async Task<long?> GetSizeAsync(string container, string blobName, CancellationToken ct)
    {
        try
        {
            var props = await service.GetBlobContainerClient(container).GetBlobClient(blobName).GetPropertiesAsync(cancellationToken: ct);
            return props.Value.ContentLength;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteIfExistsAsync(string container, string blobName, CancellationToken ct)
        => await service.GetBlobContainerClient(container).GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: ct);

    private (Uri, DateTimeOffset) GetSas(string blobName, BlobSasPermissions permissions, int minutes,
        string? downloadFileName, string? container = null, string? inlineContentType = null)
    {
        var blob = service.GetBlobContainerClient(container ?? _options.Container).GetBlobClient(blobName);
        if (!blob.CanGenerateSasUri)
            throw new InvalidOperationException("Blob client cannot sign SAS URLs. Use an account-key connection string (or add user delegation SAS).");

        var expires = DateTimeOffset.UtcNow.AddMinutes(minutes);
        var sas = new BlobSasBuilder(permissions, expires)
        {
            BlobContainerName = blob.BlobContainerName,
            BlobName = blob.Name,
            Resource = "b",
            StartsOn = DateTimeOffset.UtcNow.AddMinutes(-2),   // clock skew
        };
        if (downloadFileName is not null)
        {
            var disposition = inlineContentType is null ? "attachment" : "inline";
            sas.ContentDisposition = $"{disposition}; filename=\"{SafeHeaderFileName(downloadFileName)}\"";
        }
        if (inlineContentType is not null)
            sas.ContentType = inlineContentType;

        return (blob.GenerateSasUri(sas), expires);
    }

    private static string SafeHeaderFileName(string name)
        => new(name.Select(c => c is '"' or '\\' || char.IsControl(c) || c > 127 ? '_' : c).ToArray());
}

/// <summary>
/// Creates the container and sets blob CORS at startup so the browser can upload
/// straight to storage. Meant for local Azurite; in Azure this is infrastructure config.
/// </summary>
public sealed class BlobStorageInitializer(BlobServiceClient service, IOptions<BlobStorageOptions> options,
    ILogger<BlobStorageInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var o = options.Value;
        try
        {
            await service.GetBlobContainerClient(o.Container).CreateIfNotExistsAsync(cancellationToken: ct);

            if (o.CorsAllowedOrigins.Length > 0)
            {
                var props = (await service.GetPropertiesAsync(ct)).Value;
                props.Cors =
                [
                    new BlobCorsRule
                    {
                        AllowedOrigins = string.Join(',', o.CorsAllowedOrigins),
                        AllowedMethods = "GET,HEAD,PUT,OPTIONS",
                        AllowedHeaders = "*",
                        ExposedHeaders = "*",
                        MaxAgeInSeconds = 3600,
                    },
                ];
                await service.SetPropertiesAsync(props, ct);
            }
        }
        catch (Exception ex)
        {
            // Don't block startup: the API is still useful without storage (e.g. Azurite not running).
            logger.LogWarning(ex, "Blob storage initialization failed. Is Azurite running (docker compose up -d)?");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
