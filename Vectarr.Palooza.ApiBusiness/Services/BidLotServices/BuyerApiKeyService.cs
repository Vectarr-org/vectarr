using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class BuyerApiKeyPrincipal
    {
        public int IdentityId { get; init; }
        public int UserId { get; init; }
        public Guid KeyId { get; init; }
        public bool Banned { get; init; }
        public string Email { get; init; } = "";
    }

    public sealed class BuyerApiKeyService
    {
        private readonly VectarrPostgresDBContext _db;

        public BuyerApiKeyService(VectarrPostgresDBContext db)
        {
            _db = db;
        }

        public async Task<BuyerApiKeyCreatedModel> CreateAsync(int identityId, int userId, string name, CancellationToken cancellationToken)
        {
            var trimmed = name.Trim();
            if (trimmed.Length == 0 || trimmed.Length > BidLotLimits.MaxApiKeyNameLength)
            {
                throw new ArgumentException("Name must be 1 to 80 characters.");
            }

            var material = BuyerApiKeyCodec.Create();
            var entity = new BuyerApiKey
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = identityId,
                OwnerUserId = userId,
                Name = trimmed,
                KeyPrefix = material.Prefix,
                KeyHash = material.Hash
            };
            _db.BuyerApiKeys.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerApiKeyCreatedModel
            {
                Id = entity.PublicId,
                Name = entity.Name,
                Prefix = entity.KeyPrefix,
                Secret = material.Secret,
                CreatedAt = DateTime.SpecifyKind(entity.CreatedDate, DateTimeKind.Utc)
            };
        }

        public async Task<BuyerApiKeyListResponse> ListAsync(int identityId, CancellationToken cancellationToken)
        {
            var keys = await _db.BuyerApiKeys.AsNoTracking()
                .Where(key => key.OwnerIdentityId == identityId && !key.IsRemoved)
                .OrderByDescending(key => key.CreatedDate)
                .ToListAsync(cancellationToken);
            return new BuyerApiKeyListResponse
            {
                Keys = keys.Select(ToModel).ToList()
            };
        }

        public async Task<bool> RevokeAsync(int identityId, Guid publicId, CancellationToken cancellationToken)
        {
            var key = await _db.BuyerApiKeys.FirstOrDefaultAsync(
                row => row.PublicId == publicId && row.OwnerIdentityId == identityId && !row.IsRemoved,
                cancellationToken);
            if (key == null)
            {
                return false;
            }

            key.RevokedAt ??= DateTime.UtcNow;
            key.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<BuyerApiKeyPrincipal?> AuthenticateAsync(string secret, CancellationToken cancellationToken)
        {
            var hash = BuyerApiKeyCodec.Hash(secret);
            var key = await _db.BuyerApiKeys.FirstOrDefaultAsync(
                row => row.KeyHash == hash && !row.IsRemoved,
                cancellationToken);
            if (key == null || !BuyerApiKeyCodec.Verify(secret, key.KeyHash))
            {
                return null;
            }

            if (key.BannedAt != null)
            {
                return new BuyerApiKeyPrincipal
                {
                    IdentityId = key.OwnerIdentityId,
                    UserId = key.OwnerUserId,
                    KeyId = key.PublicId,
                    Banned = true,
                    Email = ""
                };
            }

            if (key.RevokedAt != null)
            {
                return null;
            }

            var email = await _db.Users.AsNoTracking()
                .Where(user => user.Id == key.OwnerUserId)
                .Select(user => user.Email)
                .FirstOrDefaultAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            if (key.LastUsedAt == null || key.LastUsedAt < DateTime.UtcNow.AddMinutes(-1))
            {
                key.LastUsedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }

            return new BuyerApiKeyPrincipal
            {
                IdentityId = key.OwnerIdentityId,
                UserId = key.OwnerUserId,
                KeyId = key.PublicId,
                Email = email
            };
        }

        private static BuyerApiKeyModel ToModel(BuyerApiKey key)
        {
            return new BuyerApiKeyModel
            {
                Id = key.PublicId,
                Name = key.Name,
                Prefix = key.KeyPrefix,
                CreatedAt = DateTime.SpecifyKind(key.CreatedDate, DateTimeKind.Utc),
                LastUsedAt = key.LastUsedAt.HasValue ? DateTime.SpecifyKind(key.LastUsedAt.Value, DateTimeKind.Utc) : null,
                RevokedAt = key.RevokedAt.HasValue ? DateTime.SpecifyKind(key.RevokedAt.Value, DateTimeKind.Utc) : null
            };
        }
    }
}
