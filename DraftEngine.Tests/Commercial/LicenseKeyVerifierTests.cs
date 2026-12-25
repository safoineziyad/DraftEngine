using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DraftEngine.Core.Licensing;

namespace DraftEngine.Tests.Commercial;

public sealed class LicenseKeyVerifierTests : IDisposable
{
    private readonly RSA _key = RSA.Create(3072);
    private readonly LicenseKeyVerifier _verifier;
    private readonly DateTimeOffset _now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    public LicenseKeyVerifierTests() =>
        _verifier = new LicenseKeyVerifier(_key.ExportSubjectPublicKeyInfoPem());

    public void Dispose()
    {
        _key.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Verify_AcceptsDE1RsaSha256Pkcs1KeyWithRequiredClaims()
    {
        var key = Sign(new LicensePayload
        {
            LicenseId = "license-1",
            DisplayName = "Test User",
            Email = "user@example.test",
            Product = "DraftEngine",
            Tier = "Pro",
            IssuedAt = _now.AddDays(-1),
            ExpiresAt = _now.AddDays(30),
            Plan = "pro",
            UserId = "user-1",
            SubscriptionId = "sub-1",
            Nonce = "nonce-1"
        });

        var evaluation = _verifier.Verify(key, _now);

        Assert.Equal(LicenseStatus.Valid, evaluation.Status);
        Assert.Equal("license-1", evaluation.License?.LicenseId);
        Assert.Equal("user-1", evaluation.License?.UserId);
    }

    [Fact]
    public void Verify_RejectsKeyForAnotherProduct()
    {
        var payload = ValidPayload();
        payload.Product = "OtherApp";

        var evaluation = _verifier.Verify(Sign(payload), _now);

        Assert.Equal(LicenseStatus.InvalidPayload, evaluation.Status);
        Assert.False(evaluation.IsUsable);
    }

    [Fact]
    public void Verify_RejectsTamperedPayload()
    {
        var key = Sign(ValidPayload());
        var parts = key.Split('.');
        var payloadJson = Encoding.UTF8.GetString(Decode(parts[1]));
        var tamperedJson = payloadJson.Replace("\"Tier\":\"Pro\"", "\"Tier\":\"Max\"", StringComparison.Ordinal);
        var tamperedPayload = Encode(Encoding.UTF8.GetBytes(tamperedJson));

        var evaluation = _verifier.Verify($"{parts[0]}.{tamperedPayload}.{parts[2]}", _now);

        Assert.Equal(LicenseStatus.InvalidSignature, evaluation.Status);
    }

    [Fact]
    public void Verify_RejectsMissingRequiredExpiresAtClaim()
    {
        const string payloadJson =
            """{"LicenseId":"license-1","DisplayName":"Test User","Email":"user@example.test","Product":"DraftEngine","Tier":"Pro","IssuedAt":"2026-05-01T00:00:00Z"}""";

        var evaluation = _verifier.Verify(SignRaw(payloadJson), _now);

        Assert.Equal(LicenseStatus.InvalidPayload, evaluation.Status);
    }

    [Fact]
    public void Verify_RejectsAnExpiredKeyAfterGrace()
    {
        var payload = ValidPayload();
        payload.ExpiresAt = _now.AddDays(-15);

        var evaluation = _verifier.Verify(Sign(payload), _now, TimeSpan.FromDays(14));

        Assert.Equal(LicenseStatus.Expired, evaluation.Status);
    }

    [Fact]
    public void Verify_AllowsAnExpiredKeyDuringGrace()
    {
        var payload = ValidPayload();
        payload.ExpiresAt = _now.AddDays(-3);

        var evaluation = _verifier.Verify(Sign(payload), _now, TimeSpan.FromDays(14));

        Assert.Equal(LicenseStatus.InGrace, evaluation.Status);
        Assert.True(evaluation.IsUsable);
    }

    [Fact]
    public void Verify_RejectsRevokedKey()
    {
        var payload = ValidPayload();
        payload.Revoked = true;

        var evaluation = _verifier.Verify(Sign(payload), _now);

        Assert.Equal(LicenseStatus.Revoked, evaluation.Status);
        Assert.False(evaluation.IsUsable);
    }

    [Fact]
    public void Verify_EnforcesOptionalMachineBinding()
    {
        var payload = ValidPayload();
        payload.MachineId = "machine-a";
        var key = Sign(payload);

        Assert.Equal(LicenseStatus.Valid, _verifier.Verify(key, _now, machineId: "machine-a").Status);
        Assert.Equal(LicenseStatus.MachineMismatch, _verifier.Verify(key, _now, machineId: "machine-b").Status);
    }

    private LicensePayload ValidPayload() => new()
    {
        LicenseId = "license-1",
        DisplayName = "Test User",
        Email = "user@example.test",
        Product = "DraftEngine",
        Tier = "Pro",
        IssuedAt = _now.AddDays(-1),
        ExpiresAt = _now.AddDays(30)
    };

    private string Sign(LicensePayload payload) => LicenseKeyCodec.CreateSignedLicense(payload, _key);

    private string SignRaw(string json)
    {
        var encodedPayload = Encode(Encoding.UTF8.GetBytes(json));
        var signedBytes = Encoding.ASCII.GetBytes($"{LicenseKeyCodec.Prefix}.{encodedPayload}");
        var signature = _key.SignData(signedBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{LicenseKeyCodec.Prefix}.{encodedPayload}.{Encode(signature)}";
    }

    private static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Decode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - padded.Length % 4) % 4);
        return Convert.FromBase64String(padded);
    }
}
