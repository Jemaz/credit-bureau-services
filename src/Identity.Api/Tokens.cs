using System.Security.Cryptography;
using Common;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Api;

public sealed class SigningKey
{
    public RsaSecurityKey Key { get; }

    // Note to self: the key is a file on a Docker volume. The first start creates it, and later starts reuse it, so old tokens stay
    // valid after a restart. This is for development only.
    public SigningKey(IConfiguration config)
    {
        var path = config.Required("Auth:SigningKeyPath");
        var rsa = RSA.Create(2048);
        if (File.Exists(path)) rsa.ImportFromPem(File.ReadAllText(path));
        else WritePrivate(path, rsa.ExportPkcs8PrivateKeyPem());

        Key = new RsaSecurityKey(rsa);
        Key.KeyId = Base64UrlEncoder.Encode(Key.ComputeJwkThumbprint());
    }

    public object PublicJwk()
    {
        var parameters = Key.Rsa.ExportParameters(includePrivateParameters: false);
        return new
        {
            kty = "RSA",
            use = "sig",
            alg = SecurityAlgorithms.RsaSsaPssSha256,
            kid = Key.KeyId,
            n = Base64UrlEncoder.Encode(parameters.Modulus),
            e = Base64UrlEncoder.Encode(parameters.Exponent),
        };
    }

    private static void WritePrivate(string path, string pem)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var file = new FileStream(path, options);
        using var writer = new StreamWriter(file);
        writer.Write(pem);
    }
}

public sealed class TokenIssuer(SigningKey signingKey, IConfiguration config, TimeProvider clock)
{
    // Decision: rights travel in the token, so a change takes effect at the next login. The short lifetime limits the delay.
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public TokenResponse ForUser(User user) => Issue(new()
    {
        ["sub"] = user.Id.ToString(),
        ["name"] = user.Username,
        [ClaimNames.InstitutionId] = user.InstitutionId.ToString(),
        [ClaimNames.InstitutionName] = user.Institution.Name,
        [ClaimNames.Role] = user.Role.ToString(),
        [ClaimNames.CustomerAccess] = user.CustomerAccess.ToString(),
    });

    public TokenResponse ForService(string clientId) => Issue(new()
    {
        ["sub"] = clientId,
        [ClaimNames.Role] = AuthorizationExtensions.ServiceRole,
    });

    private TokenResponse Issue(Dictionary<string, object> claims)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        claims["jti"] = Guid.NewGuid().ToString();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = config.Required("Auth:Issuer"),
            Audience = config.Required("Auth:Audience"),
            IssuedAt = now,
            NotBefore = now,
            Expires = now + Lifetime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(signingKey.Key, SecurityAlgorithms.RsaSsaPssSha256),
        });
        return new TokenResponse(token, "Bearer", (int)Lifetime.TotalSeconds);
    }
}
