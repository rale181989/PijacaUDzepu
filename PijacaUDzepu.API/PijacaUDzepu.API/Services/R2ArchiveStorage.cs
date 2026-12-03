using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Services;

// Arhiva porudžbina u PRIVATNOM Cloudflare R2 bucket-u (R2__ArchiveBucket), odvojenom od javnog bucket-a sa slikama:
// fajlovi nemaju javni URL. Koristi iste R2 ključeve kao slike (R2__AccountId, R2__AccessKeyId, R2__SecretAccessKey).
// Bez R2__ArchiveBucket arhiva je isključena i stare porudžbine ostaju u bazi.
public class R2ArchiveStorage : IArchiveStorage
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;

    public R2ArchiveStorage(IConfiguration config)
    {
        _bucket = config["R2:ArchiveBucket"]!;
        var s3Config = new AmazonS3Config
        {
            ServiceURL = $"https://{config["R2:AccountId"]}.r2.cloudflarestorage.com",
            AuthenticationRegion = "auto",
            ForcePathStyle = true,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
        _client = new AmazonS3Client(new BasicAWSCredentials(config["R2:AccessKeyId"], config["R2:SecretAccessKey"]), s3Config);
    }

    public static bool IsConfigured(IConfiguration config) =>
        new[] { "AccountId", "AccessKeyId", "SecretAccessKey", "ArchiveBucket" }
            .All(k => !string.IsNullOrWhiteSpace(config[$"R2:{k}"]));

    public async Task<string> Save(byte[] content, string key, string contentType)
    {
        using var stream = new MemoryStream(content);
        await _client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = stream,
            ContentType = contentType,
            DisablePayloadSigning = true
        });
        return key;
    }
}
